"""One-time manual repair of the inspected disposable DEMO-HQ fixture. Python 3."""
import argparse
from contextlib import ExitStack
import os
import subprocess


SITE = "b0000000-0000-4000-8000-000000000001"
TENANT = "a0000000-0000-4000-8000-000000000001"
REVISION = "1e721357-07c1-4df3-9344-a4ec977b33f4"
CREATED = "2026-12-03 15:09:52.205819+00"
MVP_ANCHOR = "382476ad-8670-5fd0-9f8a-0c56327886a3"  # MVP-SEED-V1 site/01


def local_containers():
    if os.environ.get("DOCKER_HOST"):
        raise ValueError("Remove DOCKER_HOST before selecting the local smartpark-schema project.")
    context = subprocess.check_output(["docker", "context", "show"], text=True).strip()
    docker = ["docker", "--context", context]
    endpoint = subprocess.check_output(docker + [
        "context", "inspect", context, "--format", "{{.Endpoints.docker.Host}}"
    ], text=True).strip()
    if endpoint not in {"npipe:////./pipe/docker_engine", "npipe:////./pipe/dockerDesktopLinuxEngine",
                        "unix:///var/run/docker.sock"}:
        raise ValueError("A local Docker endpoint is required.")
    ids = {}
    for service in ("user", "facility", "payment", "operations"):
        matches = subprocess.check_output(docker + [
            "ps", "-q", "--no-trunc", "--filter", "label=com.docker.compose.project=smartpark-schema",
            "--filter", f"label=com.docker.compose.service={service}-db"
        ], text=True).splitlines()
        if len(matches) != 1:
            raise ValueError(f"Expected exactly one running smartpark-schema {service}-db.")
        ids[service] = matches[0]
    return docker, ids


def send(session, sql):
    session.stdin.write(sql + "\n")
    session.stdin.flush()


def repair(docker, ids, *, apply=False):
    # Retain the locks in all four sessions through the single Operations commit.
    # Closing a session on any error rolls back its open transaction.
    with ExitStack() as stack:
        def guard(service, anchors, empty, predicate):
            db = f"smartpark_{service}"
            session = stack.enter_context(subprocess.Popen(
                docker + ["exec", "-i", ids[service], "psql", "-XqAt", "-v", "ON_ERROR_STOP=1",
                          "-U", db, "-d", db], stdin=subprocess.PIPE, stdout=subprocess.PIPE, text=True
            ))
            tables = anchors.split() + empty.split()
            mode = "SHARE ROW EXCLUSIVE" if service == "operations" else "SHARE"
            lock = f"LOCK TABLE {', '.join('public.' + t for t in tables)} IN {mode} MODE NOWAIT;"
            checks = [predicate] + [f"NOT EXISTS (SELECT FROM {t})" for t in empty.split()]
            if apply:
                checks.append("""NOT EXISTS (SELECT FROM pg_stat_activity WHERE datname=current_database()
                                 AND pid<>pg_backend_pid() AND backend_type='client backend')""")
            send(session, f"""
BEGIN {'READ WRITE' if apply else 'READ ONLY'};
SET LOCAL search_path TO pg_catalog, public;
SET LOCAL timezone TO 'UTC';
{lock if apply else ''}
SELECT current_database()='{db}' AND current_user='{db}'
   AND current_setting('server_version_num')::int / 10000 = 16
   AND ({') AND ('.join(checks)});
""")
            if session.stdout.readline().strip() != "t":
                raise ValueError(f"{service}: fixture, dependency or exclusive maintenance check failed.")
            return session

        tenant_check = f"""
            EXISTS (SELECT FROM tenants WHERE id='{TENANT}' AND code='DEMO-OWNER'
                    AND status='ACTIVE' AND deleted_at IS NULL)
            AND NOT EXISTS (SELECT FROM tenants WHERE id='{MVP_ANCHOR}')"""
        guard("user", "tenants accounts", "account_access_decisions", tenant_check + f"""
            AND (SELECT count(*) FROM accounts WHERE tenant_id='{TENANT}' AND role_code='BUSINESS_OWNER'
                 AND site_id IS NULL AND deleted_at IS NULL AND status='ACTIVE')=1
            AND (SELECT count(*) FROM accounts WHERE tenant_id='{TENANT}' AND role_code='SITE_OPERATOR'
                 AND site_id='{SITE}' AND deleted_at IS NULL AND status='ACTIVE')=1""")
        guard("facility", "tenants parking_sites spatial_units parking_slots", "", tenant_check + f"""
            AND EXISTS (SELECT FROM parking_sites WHERE id='{SITE}' AND tenant_id='{TENANT}'
                        AND site_code='DEMO-HQ' AND status='ACTIVE' AND deleted_at IS NULL)
            AND (SELECT count(*) FROM spatial_units WHERE site_id='{SITE}' AND deleted_at IS NULL)=2
            AND (SELECT count(*) FROM parking_slots WHERE site_id='{SITE}' AND deleted_at IS NULL)=48""")
        guard("payment", "tariffs policy_revisions", """
            reservation_quotes payment_orders payment_transactions invoices refund_requests provider_webhooks
            subscription_closure_compensations subscription_financial_terms subscription_financial_term_revisions
            checkout_signing_bindings "InboxState" "OutboxMessage" "OutboxState"
        """, f"""
            (SELECT count(*) FROM tariffs)=2 AND (SELECT count(*) FROM policy_revisions)=2
            AND (SELECT count(*) FROM tariffs t JOIN policy_revisions r ON r.policy_id=t.id
                 WHERE (t.id,r.id,t.vehicle_type) IN (
                    ('c0000000-0000-4000-8000-000000000001','d0000000-0000-4000-8000-000000000001','CAR'),
                    ('c0000000-0000-4000-8000-000000000002','d0000000-0000-4000-8000-000000000002','MOTORCYCLE'))
                   AND t.site_id='{SITE}' AND t.tenant_id='{TENANT}' AND t.is_active AND t.deleted_at IS NULL
                   AND r.policy_type='TARIFF' AND r.revision_number=1 AND r.scope_type='SITE'
                   AND r.scope_id=t.site_id AND r.policy_values=t.tariff_rules AND r.effective_to IS NULL)=2""")
        operations = guard("operations", "operational_policies site_capacity_pools reservation_quota_configs", """
            operational_policy_drafts reservations reservation_terms reservation_requests parking_sessions
            slot_allocations reservation_admission_sagas reservation_cancellation_evidence
            reservation_cancellation_requests reservation_cancellation_sagas structure_site_state
            session_fines session_checkout_preparations financial_appeals financial_appeal_history
            parking_pass_plans parking_pass_plan_revisions pass_subscription_requests monthly_passes
            subscribed_vehicles access_items operational_incidents operational_incident_history
            conflict_recovery_records violation_findings slot_override_audits outbox_events
            "InboxState" "OutboxMessage" "OutboxState"
        """, f"""
            (SELECT count(*) FROM operational_policies)=1
            AND EXISTS (SELECT FROM operational_policies p WHERE id='{REVISION}'
                AND tenant_id='{TENANT}' AND site_id='{SITE}' AND version=1 AND is_active
                AND effective_from='{CREATED}' AND created_at=effective_from AND updated_at=created_at
                -- UTC fingerprint covers every column, including all seven legacy values,
                -- NULL publication/idempotency metadata, open end and missing explicit choice.
                AND md5(to_jsonb(p)::text)='63c3dd1ec4187f602c27a2e673601286')
            AND (SELECT count(*) FROM site_capacity_pools WHERE tenant_id='{TENANT}' AND site_id='{SITE}')=2
            AND (SELECT count(*) FROM reservation_quota_configs WHERE tenant_id='{TENANT}' AND site_id='{SITE}')=2
            AND (SELECT array_agg(vehicle_type ORDER BY vehicle_type) FROM site_capacity_pools
                 WHERE tenant_id='{TENANT}' AND site_id='{SITE}' AND updated_at='{CREATED}'
                   AND spatial_unit_id IS NULL AND (vehicle_type,total_capacity,max_reservation_quota)
                       IN (('CAR',48,4),('MOTORCYCLE',2,2))
                   AND backup_count=0 AND occupied_count=0 AND protected_count=0
                   AND pending_payment_count=0 AND current_reserved_count=0)::text='{{CAR,MOTORCYCLE}}'
            AND (SELECT array_agg(vehicle_type ORDER BY vehicle_type) FROM reservation_quota_configs
                 WHERE tenant_id='{TENANT}' AND site_id='{SITE}' AND is_active AND created_at='{CREATED}'
                   AND updated_at=created_at AND (vehicle_type,max_reservation_quota)
                       IN (('CAR',4),('MOTORCYCLE',2)))::text='{{CAR,MOTORCYCLE}}'""")
        if not apply:
            return
        send(operations, f"""
UPDATE operational_policies SET arrival_late_tolerance_enabled=true, arrival_late_tolerance_minutes=NULL,
    payment_hold_duration_minutes=NULL, min_reservation_duration_minutes=NULL, max_reservation_duration_hours=NULL,
    reservation_protection_window_hours=NULL, allocation_lead_time_minutes=NULL, occupancy_validity_timespan_hours=NULL,
    updated_at=CURRENT_TIMESTAMP WHERE id='{REVISION}' RETURNING id;
""")
        if operations.stdout.readline().strip() != REVISION:
            raise ValueError("The inspected revision was not updated.")
        send(operations, "COMMIT;\n\\echo REPAIR_COMMITTED")
        if operations.stdout.readline().strip() != "REPAIR_COMMITTED":
            raise RuntimeError("Commit was not acknowledged. Inspect the revision before retrying.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--apply", action="store_true",
                        help="Apply the single guarded Operations update during exclusive local maintenance.")
    args = parser.parse_args()
    try:
        repair(*local_containers(), apply=args.apply)
    except (OSError, ValueError, RuntimeError, subprocess.CalledProcessError) as exc:
        raise SystemExit(str(exc))
    print(f"Committed DEMO-HQ fixture repair for {REVISION}." if args.apply else
          f"Read-only checks passed for DEMO-HQ {REVISION}.")
