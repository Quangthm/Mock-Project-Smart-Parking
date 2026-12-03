# SmartPark Data Dictionary — Recorded Deployment Profile

This dictionary records the canonical deployment profile: 6 physical databases and 7 base DDL files, with no SQL overlays. T4-approved runtime deviations are consolidated into their service-owned base scripts. The User & Access section reflects the one-role-per-Account clean-install schema and the consolidated UserDb base, including session/replay, MFA, Owner setup and MassTransit persistence. These are repository definitions, not a claim that a development database has been reset. Other v1.1 gaps remain [DB25–DB33](alignment-backlog.md#v11-schema-and-seed-alignment-pending).

## 1. Global persistence strategies

- **UTC:** all `TIMESTAMPTZ` values are stored in UTC; presentation converts to the site's local timezone.
- **GUIDs:** entity identifiers generally use `UUIDv4` (`uuid_generate_v4()`); tests may use fixed UUIDs. `roles.code` is a `VARCHAR(50)` business primary key, not a UUID.
- **Tenant scope:** `tenant_id` is denormalized on most business tables. Cross-database references (`tenant_id`, `site_id`, `account_id`, `slot_id`, `reservation_id`) are **logical UUIDs**, not physical FKs.
- **RLS:** Row-Level Security is **not enabled** in the deployed schema. It must be enabled with explicit policies if required.
- **Soft delete:** identities and physical resources use `deleted_at`; audit tables retain history via `RESTRICT`/`SET NULL`.

## 2. User & Access DB (`smartpark_user`)

Base: [`01-user-access-service-db.sql`](../../../scripts/database/microservices/01-user-access-service-db.sql), which creates the direct Account-to-Role relationship and the canonical UserService runtime schema. Fresh setup applies this base and runs the read-only [UserDb verifier](../../../scripts/database/test/verify-user-access-schema.sql). Existing/partial databases require a separately reviewed migration.

| Table | Key columns / rules |
|---|---|
| `users` | `id`, `phone`, `email`, `password_hash`, `full_name`, `company_name`, `access_version`, `status` (`ACTIVE`, `INACTIVE`, `LOCKED`, `PENDING_APPROVAL`, `PENDING_VERIFICATION`, `REJECTED`), `failed_login_attempts`, `locked_until`; SPARK-237 administrative restrictions `admin_locked_at`/`admin_locked_reason` and `admin_disabled_at`/`admin_disabled_reason`, each pair guarded by a `chk_users_admin_*_pair` CHECK (both NULL or both set with a non-blank reason); no generic `onboarding_complete` |
| `tenants` | Organization root; `code`, `name`, `contact_email`, `contact_phone`, `tax_code`, `status` (`ACTIVE`, `INACTIVE`, `SUSPENDED`) |
| `accounts` | Contextual account; `user_id`, required `role_code VARCHAR(50)` FK to `roles.code` with `ON DELETE RESTRICT`, nullable `tenant_id`/`site_id`, `status`, and SPARK-237 `admin_disabled_at`/`admin_disabled_reason` with `chk_accounts_admin_disable_pair`; one user may have multiple accounts, each with exactly one role. Nonunique `idx_accounts_role_code` allows many accounts to share a role. **No `permissions` column** — the retired Account permission array was dropped |
| `roles` | `code VARCHAR(50)` PK; **7 seeded codes:** `DRIVER`, `OWNER`, `OPERATOR`, `ADMIN`, `BUSINESS_OWNER`, `SITE_OPERATOR`, `PLATFORM_ADMIN` |
| `vehicles` | `account_id`, `original_plate`, `normalized_plate`, `vehicle_type`; active-plate uniqueness via `uq_active_vehicle_plate` |
| `user_refresh_tokens` | Refresh-token lifecycle; unique `token_hash` and `access_token_id`, `last_refreshed_at`, nullable legacy `account_id` and composite FK `(account_id,user_id) → accounts(id,user_id)` with restrictive deletion; trigger freezes both binding identifiers. New sessions always bind an Account; legacy NULL bindings require new login |
| `rotated_session_proofs` | Consumed access-token IDs and session/user proof data for refresh replay checks; session/user FKs cascade |
| `driver_registrations` | OTP hash, channel, expiry, failed attempts |
| `system_terms_and_conditions` | Versioned legal terms |
| `owner_applications` | Owner onboarding; `status` (`pending`, `approved`, `rejected`), review fields, `tenant_id` |
| `operator_grants` | 1-1 with operator account (`account_id` PK, `created_by`, `created_at`); provenance of the assignment only. **No `permissions` column and no permission `CHECK` constraints** — site-scoped operator authorization is derived from the assigned Account, not a stored permission array |
| `user_access_audit_events` | SPARK-237 administrative access audit; `event_id` PK, `actor_user_id`/`actor_role`, `target_user_id`, nullable `target_account_id` (composite FK to `accounts(id, user_id)`), `scope` (`USER`/`ACCOUNT`), `action` (six explicit codes), `prior_state`/`resulting_state` JSONB, `reason` (non-blank, ≤500), optional `idempotency_key`/`request_fingerprint`/`correlation_id`, `revoked_session_count`, `occurred_at`; unique `(actor_user_id, idempotency_key)` where the key is present |
| `auth_challenges` | Short-lived authentication challenges |
| `workflow_deliveries` | Durable workflow/event delivery records |
| `mfa_credentials`, `mfa_recovery_codes` | TOTP/MFA credentials, pending protected secret and hashed one-time recovery codes |

Versioned `OperatorAccessChanged` integration events are captured through the scoped MassTransit EF Bus Outbox in the same UserDb transaction as their mutations. The EF inbox deduplicates the consumer; its only action is a SignalR invalidation hint, after which clients reload authoritative state. SPARK-237 administrative access changes reuse the same bus outbox: each committed change stages a `user_access_audit_events` row plus an `AuditProjectionEvent` (MessageId = `event_id`) in one transaction, and Notification & Audit deduplicates it by `EventId` into `central_audit_projections`. Session revocation hints are sent after commit to the `/hubs/access` user or account group and never require a client logout call.

Runtime role mapping: `PLATFORM_ADMIN`/`ADMIN` → admin; `BUSINESS_OWNER`/`OWNER` → owner; `SITE_OPERATOR`/`OPERATOR` → operator; `DRIVER` → driver.

The authenticated session's exact Account remains authoritative. Current access rechecks User, Account, Role and session state; action permissions and resource membership are separate checks. Account-level and Operator-grant permission arrays were retired by SPARK-237: an Operator's authority comes from the assigned Account and site scope, and Owner/Admin authority comes from the current Role. Administrative lock/disable is a distinct, audited restriction stored in the `admin_*` column pairs; it never overwrites an independent authentication lockout or review state. Role codes do not grant implicit Admin access to Owner/Operator resources. Account creation/bootstrap supplies `role_code` directly; the Admin seed receives `ADMIN`. Account creation time remains `accounts.created_at`, with no separate role-assignment timestamp.

## 3. Facility & Parking DB (`smartpark_facility`)

Base: `02-facility-service-db.sql` + `03a-parking-structure-ops-service-db.sql`.

| Table | Key columns / rules |
|---|---|
| `parking_sites` | `tenant_id`, `site_code`, `name`, `address`, `latitude`, `longitude`, `total_physical_capacity`, `status` (`PENDING_APPROVAL`, `ACTIVE`, `INACTIVE`, `MAINTENANCE`, `SUSPENDED`) |
| `spatial_units` | `tenant_id`, `site_id`, `parent_id`, `path`, `unit_type` (`ZONE`, `FLOOR`, `BLOCK`), `name`, `max_capacity` |
| `spatial_unit_capacities` | Static `max_capacity` per `(spatial_unit_id, vehicle_type)`; no dynamic counters |
| `parking_slots` | `slot_code`, `slot_type` (`STANDARD`, `EV`, `DISABLED`, `VIP`), `coordinates_3d`, `physical_state` (`AVAILABLE`, `OCCUPIED`, `UNKNOWN`, `MAINTENANCE`, `UNAVAILABLE`), runtime `supported_vehicle_type`, runtime `reservation_state` (`PROTECTED`, `RESERVED`, `BACKUP`, `NULL`) |
| `slot_compatibilities` | Allowed `vehicle_type` per slot; unique `(slot_id, vehicle_type)` |
| `parking_access_paths` | `path_code`, `from_unit_id`, `to_unit_id`, `map_data`; unique active code per site |
| `structure_operations` | Idempotent structure changes; `request`, `status` (`pending`, `failed`, `completed`), `physical_committed`; unique `(site_id, idempotency_key)` |
| `structure_slot_audit` | Slot audit; `site_id` RESTRICT, `slot_id` SET NULL |
| `structure_change_audit` | Before/after JSON snapshots; `site_id` RESTRICT, `operation_id` SET NULL |
| `structure_backup_policies` (03a) | `unit_id` (arch name `spatial_unit_id`), `vehicle_type`, `count` (arch name `backup_count`); unique site/unit policy indexes |
| `operator_incident_events` (03a) | `tenant_id`, `site_id`, `actor_id`, `incident_type`, `details`, `status` (`reported`, `resolved`) |

Facility base `02-facility-service-db.sql` defines the `tenants` local copy (D5), `structure_synchronizations` (D1/Q2), `support_tickets`/`operator_notifications`/`operator_audit_logs` (D3/D6), slot constraints `ck_deleted_slot_safe` + `uq_site_slot_code_ci` (D4), and `owner_onboarding_provisions` for idempotent owner provisioning.

## 4. Reservation & Operations DB (`smartpark_operations`)

Base: `03b-reservation-operations-service-db.sql`.

| Table | Key columns / rules |
|---|---|
| `reservation_quota_configs` | `id`, `tenant_id`, `site_id`, `vehicle_type`, nonnegative `max_reservation_quota`, `is_active`, `created_at`, `updated_at`. Unique tenant/site/category scope. Only an active row sets a limit. |
| `operational_policies` | Arrival tolerance, payment hold, min/max reservation duration, protection window, allocation lead time |
| `reservations` | `tenant_id`, `site_id`, `account_id`, target unit/slot, plate, time range, `status` (incl. `UNFULFILLABLE`), `confirmed_at`, `hold_expires_at`, `version`; GiST exclusion per vehicle |
| `parking_sessions` | `reservation_id`, `access_item_id`, `current_slot_id`, `location_scanned_at`, plate, entry/exit times, `session_status` (`ACTIVE`, `PENDING_PAYMENT`, `COMPLETED`, `OVERSTAYED`, `DISPUTED`) |
| `slot_allocations` | `reservation_id`, `parking_session_id`, `slot_id`, allocated time range; GiST exclusion on slot + time |
| `access_items` | Card/QR/LicensePlate/RFID; `status` (`AVAILABLE`, `IN_USE`, `LOST`, `DISABLED`) |
| `monthly_passes` | `entitlement_type` only `WHEN_SPACE_AVAILABLE`; validity range; GiST exclusion per vehicle |
| `operational_incidents` | `incident_type` (`LOST_TICKET`, `UNKNOWN_SLOT_STATE`, `CHECKOUT_MISMATCH`, `OTHER`), `status` (`OPEN`, `IN_PROGRESS`, `RESOLVED`, `CLOSED`) |
| `search_facility_projections` | Search/read model: coordinates, operational status, open flag |
| `audit_logs` | Gate/operator audit; append-only |

Base `03b-reservation-operations-service-db.sql` defines `site_capacity_pools` (D7) with `total_capacity`, `max_reservation_quota`, `current_reserved_count`, `pending_payment_count`, `occupied_count`, `protected_count`, `backup_count`; `structure_edit_holds`, `structure_site_state` + guard triggers; `structure_release_receipts`; the `confirmed_at` trigger; and `parking_sessions.location_scanned_at`.

## 5. Payment & Pricing DB (`smartpark_payment`)

Base: `04-payment-pricing-service-db.sql`; 7 tables: `tariffs`, `policy_revisions`, `payment_orders`, `payment_transactions`, `invoices`, `refund_requests`, `provider_webhooks`. Key invariants: `payment_orders.idempotency_key` unique; `provider_webhooks` unique `(provider, provider_event_id)`; `invoices.invoice_number` unique; money `CHECK (amount >= 0)` and formula checks.

## 6. Notification & Audit DB (`smartpark_notification`)

Base: `05-notification-audit-service-db.sql`; 6 tables: `notification_templates`, `push_device_tokens`, `durable_notifications`, `support_tickets`, `support_ticket_messages`, `central_audit_projections`. `support_tickets` here is the SRS shape; the BE-shape copy in `smartpark_facility` is temporary D6 debt.

## 7. IoT & Recognition DB (`smartpark_iot`)

Base: `06-iot-recognition-service-db.sql`; 6 tables: `devices`, `lpr_events`, `sensor_telemetries`, `assistant_conversations`, `assistant_messages`, `assistant_tool_runs`.

## 8. Deployment deltas

| Mã | Delta |
|---|---|
| D1 | `03a` → `smartpark_facility`; `03b` → `smartpark_operations` |
| D4 | 7 role seeds; 2 `parking_slots` runtime columns; `unit_id`/`count` renames |
| D5 | `tenants` canonical in User DB, local copy in parking |
| D6 | BE-shape `support_tickets` in Facility base (temporary) |
| D7 | `site_capacity_pools` defined in Reservation base |

See `docs/04-testing/reports/refactor-Docker Setup & Function Test/10-db-docs-deployment-alignment.md` for the full decision record.

## 9. v1.1 target mapping, not deployed schema

User applications/terms need protected original/replacement document evidence and independent additional-lot proposal identity (DB25); User/Account status and credentials need simulation/scoped setup and activation (DB26), while the sole-seeded-Admin guard and the audited administrative lock/disable/re-enable restrictions are now implemented by SPARK-237 in the User & Access base schema. The fake VNeID API returns a GUID substitute linked to the user and persisted by User & Access under the [21 October clarification](../../05-project-management/decision-log/2026-10-21-vneid-simulation-guid.md); concrete field/schema and retry consistency remain pending, with no claim that a deployed column exists. This simulated identifier is neither government verification nor an auth token. `approved` or `ACTIVE` alone cannot prove provisioning/opening (DB27). `monthly_passes` and Payment subject enums do not demonstrate yearly periods/policies (DB28); Facility cascades and soft-delete timestamps do not prove atomic descendant/dependency handling or retained vehicle bindings (DB29/DB30). Discovery projections need source/freshness and current-tariff versus interval-total semantics (DB32); delivery labels need notification-only retry and queued/delivered distinction (DB33). All schema/seed work and the documentation-approved future development reset remain pending (DB31).
