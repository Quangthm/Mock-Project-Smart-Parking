-- Local demo monthly pass plan for the existing DEMO-HQ site.
BEGIN;

DO $$
BEGIN
    IF current_database() <> 'smartpark_operations' OR current_user <> 'smartpark_operations' THEN
        RAISE EXCEPTION 'Unexpected database identity for Operations pass seed';
    END IF;
END
$$;

INSERT INTO parking_pass_plans (
    id, tenant_id, site_id, product_type, entitlement_type, is_enabled, status,
    active_revision, draft_revision, draft_payload, created_by, updated_by, created_at, updated_at
)
VALUES (
    :'plan_id'::uuid,
    :'tenant_id'::uuid,
    :'site_id'::uuid,
    'MONTHLY',
    'WHEN_SPACE_AVAILABLE',
    TRUE,
    'PUBLISHED',
    1,
    NULL,
    NULL,
    :'actor_id'::uuid,
    :'actor_id'::uuid,
    CURRENT_TIMESTAMP,
    CURRENT_TIMESTAMP
)
ON CONFLICT (id) DO NOTHING;

INSERT INTO parking_pass_plan_revisions (
    id, plan_id, tenant_id, site_id, revision_number, product_type, zone_id,
    vehicle_types, ordinary_coverage_rules, contract_timezone, effective_from,
    effective_to, publish_note, idempotency_key, idempotency_payload_hash,
    published_by, created_at
)
VALUES (
    :'plan_revision_id'::uuid,
    :'plan_id'::uuid,
    :'tenant_id'::uuid,
    :'site_id'::uuid,
    1,
    'MONTHLY',
    NULL,
    '["CAR","MOTORCYCLE"]'::jsonb,
    '{"dayCovered":true,"nightCovered":true,"excludedZoneIds":[]}'::jsonb,
    'Asia/Ho_Chi_Minh',
    CURRENT_TIMESTAMP,
    NULL,
    'Local demo pass offers',
    'demo-monthly-pass-v1',
    NULL,
    :'actor_id'::uuid,
    CURRENT_TIMESTAMP
)
ON CONFLICT (id) DO NOTHING;

COMMIT;
