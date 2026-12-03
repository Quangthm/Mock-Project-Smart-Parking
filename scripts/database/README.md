# Database scripts - read this before using anything here

## Reservation first-slice declarations and defaults

Use original `microservices/03b-reservation-operations-service-db.sql` and the Account-current declarations in original `microservices/01-user-access-service-db.sql`. No new schema overlay is supplied. After an isolated aligned Operations schema is ready, manually apply `seeds/03b-reservation-policy-defaults.sql`; this explicitly authorized seed never overwrites defaults/history on replay. Choose late tolerance per site explicitly. The full policy catalogue is a separate owner task.

These CREATE declarations do not upgrade existing tables or remove deployed triggers. Do not run automatic migration/reset as a substitute for an existing-volume transition decision. [Deployment checklist](../../docs/04-testing/reports/SPARK-273-deployment-checklist.md) distinguishes offline tests, PostgreSQL/broker checks and blocked booking acceptance.

The initializer now defines `reservation_quota_configs`. Normal named-slot CAR bookings require no commercial quota seed. For a populated Operations database, use the separately authorized [local adoption steps](../../docs/02-architecture/database/microservices/03-parking-operations-service-db-docs.md#local-adoption-of-the-reservation-quota-schema) before starting the matching application or running the updated demo seed.


This directory contains **two generations** of schema scripts. Only one of them is
current. Evaluated against the wrong one, the design docs and the running database
will disagree in ways that look like application bugs.

## 1. Canonical (use this)

### Consolidated initialization and existing-volume upgrades (2026-12-03)

Six service databases use **seven** canonical SQL files: Facility loads both `02` and
`03a`. Fresh Compose initialization mounts only `microservices/*.sql`:

- `02-facility-service-db.sql` includes the Facility MassTransit
  inbox/outbox with preflight and post-upgrade verification, and discovery publication
  tables/functions/triggers. No existing site is automatically published.
- `03b-reservation-operations-service-db.sql` includes the realtime event outbox,
  lease column and indexes used to claim and broadcast pending refreshes.
- `06-iot-recognition-service-db.sql` declares the final Assistant management,
  connection-test, Account-owned conversation/message/request and current-chat schema.

For an initialized supported base, `apply-workflow-migrations.ps1` skips the full
base and reuses bounded, rerunnable canonical sections for the Facility transactional outbox
and Operations realtime outbox. Facility outbox runs in a transaction with a five-second
lock timeout, verifies column/constraint/index compatibility, and aborts on conflict.
Operations checks the realtime worker's column types, nullability and event primary
key inside the upgrade transaction. Its existing MassTransit section provisions the
three EF tables and indexes. The runner probes quoted MassTransit names via SQL stdin
on both services. For an existing Operations MassTransit installation with an unknown
shape, compare its columns, keys and indexes with section SPARK-393 before rollout.
Existing Facility projection ledgers and the Operations per-site sequence allocator
can remain in place with their historical rows.
Do not reset volumes to repair an incompatible schema or erase pending messages.

Discovery and Assistant **existing-data upgrades remain manually reviewed**. Their
historical scripts in `migrations/` remain available, as do standalone SPARK-244
integration migrations used for older deployments and replay regression checks.
Do not reapply discovery's one-time CREATE migration after initializing the consolidated
Facility base. Do not replay S05 to infer Account ownership or clear credentials/history.
The Assistant runner still verifies its actual datasource before startup; the IoT base
sentinel alone does not prove an existing Assistant schema is current.

Offline checks (no Docker/database access):

```powershell
.\scripts\test-canonical-database-setup.ps1
.\scripts\test-assistant-migration-plan.ps1
```

The first check intercepts Docker calls to exercise empty/current/legacy/error runner
paths and compares consolidated DDL with the reviewed migration sources. It does not
execute PostgreSQL. Once an isolated Docker environment is available, the existing
Facility/PostgreSQL tests and `scripts/test-assistant-postgres.ps1` verify real DDL,
replay, legacy conversion and application persistence. These integration checks must
not be run against shared development databases.

### User image upgrade and rollback (SPARK-373)

- Fresh UserDb base SQL includes media assets/holds and nullable avatar/vehicle asset FKs. For an initialized supported UserDb, use the reviewed `scripts/apply-workflow-migrations.ps1` path: existing session/outbox preflight, rerunnable the bounded media section of `microservices/01-user-access-service-db.sql`, then `test/verify-user-media-schema.sql` and existing verification. Do not use the media post-check to reject a pre-media database before applying its media section.
- Preserve existing rows, IDs, bindings and legacy URL columns. No automatic backfill or external URL download occurs. Run `test/inventory-user-media.sql` only with authorization for the intended UserDb; its aggregate categories distinguish managed metadata, pending assets, external URLs, missing references and unresolved ownership without outputting personal/provider values. A ready row is not proof that remote bytes still exist. Real deployment counts have NOT RUN in this task.
- Reconcile unknown outcomes by the persisted exact locator and verified hash/byte count. Existing pending rows survive restart. Absent bytes require authorized same-key resubmission; exhausted/ambiguous retries require owner-led investigation. Never manufacture ownership from an HTTPS string.
- Rollback: disable `SMARTPARK_USER_MEDIA_ENABLED` and restart the affected User host through the approved operational process. Keep all metadata and legacy columns. This stops media operations but does **not** restore the removed HTTPS-string registration contract. A code rollback must restore its matching frontend/API together; newly managed images have no synthesized legacy provider URL and may require re-upload in old clients. Do not drop the additive schema or erase pending provider evidence. No application runtime/database rollback was executed here.
- Automatic physical deletion is deferred as [USER-MEDIA-CLEANUP-01](../../docs/05-project-management/decision-log/2026-11-06-user-media-cleanup-deferral.md). Expired reads are blocked now; byte removal, hold/delete serialization and provider original/derived/cache/backup proof remain pending. A later worker can query persisted deadlines; no process must have been counting down since admission.

This image migration does not implement Partner PDF versions, terms replacement, Admin review transport or DB25. [User image API contract](../../docs/03-design/api/user-images-api-design.md).

| Path | What it is |
| :--- | :--- |
| `microservices/01-user-access-service-db.sql` | user / auth / access schema |
| `microservices/02-facility-service-db.sql` | parking lots, spatial units, slots, paths, operations, structure sync, maintenance windows, operator tables |
| `microservices/03a-parking-structure-ops-service-db.sql` | structure-ops schema |
| `microservices/03b-reservation-operations-service-db.sql` | reservations, `slot_allocations`, sessions, capacity pools, structure safety holds, receipts, versioned reservation policies, pass plans (`SPARK-331`) and transactional outbox (application guards; no Operations triggers) |
| `microservices/04-payment-pricing-service-db.sql` | payment, pricing, policy, subscription financial terms and closure compensations (`SPARK-331`) |
| `microservices/05-notification-audit-service-db.sql` | notification, audit |
| `microservices/06-iot-recognition-service-db.sql` | IoT recognition |
| `seeds/` | demo data plus explicitly approved reservation policy defaults; never schema |

The database is created by `compose.schema-integration.yml` (six databases, one per
service, canonical microservice base scripts mounted as init scripts) and driven by
`setup.ps1`. `parking_sessions.location_scanned_at` is part of the initial
`microservices/03b-reservation-operations-service-db.sql` schema. There is no
Operation scan overlay. For an existing OperationDb, the workflow script only
verifies this column. Its outbox upgrades apply independently. A missing column
requires a separately reviewed migration or an explicitly authorized clean rebuild.
- User & Access MFA, refresh/replay, and Owner lot-setup requirements are part of `microservices/01-user-access-service-db.sql`.
- Facility owner-onboarding, structure synchronizations, slot constraints, maintenance windows, and operator support tables are consolidated directly into `microservices/02-facility-service-db.sql`.
- Operation capacity pools, structure safety holds, edit guards, release receipts, and reservation confirmation triggers are consolidated directly into `microservices/03b-reservation-operations-service-db.sql`.

There is no single-database compose file any more:
`docker-compose.yml` and `scripts/database/docker-compose-smartpark.yml` were deleted.

## 2. Legacy (do not use, do not evaluate against)

`05.1-Database-Scripts.sql` through `05.12` are the old single-database monolith
and incremental patches. User-specific MFA, session-hardening and owner-setup
schema is consolidated into `microservices/01-user-access-service-db.sql`.
Facility schema is consolidated into `microservices/02-facility-service-db.sql`.
Operation/Reservation schema is consolidated into `microservices/03b-reservation-operations-service-db.sql`.

`integration/01..03` are legacy alignment scripts; their current schema statements
are consolidated into the canonical microservice base scripts.

Rules:

1. Do not mount legacy `05.1`–`05.12` files into `docker-entrypoint-initdb.d`.
2. Do not use `05.x` to judge whether a design document is correct. Use `microservices/`.
3. Do not add new statements to `05.x`. Put them in `microservices/`.
4. `scripts/apply-workflow-migrations.ps1` registers only canonical base scripts.
   Its legacy guard rejects `05.1`–`05.12` and `integration/0[123]*.sql`.

## 3. Known divergences (why the rule matters)

| Topic | Legacy (`05.x`) | Canonical | Effect if the legacy file is used |
| :--- | :--- | :--- | :--- |
| `slot_allocations.allocation_status` | `VARCHAR(50) NOT NULL`, **no CHECK** | `CHECK IN ('RESERVED','OCCUPIED','RELEASED')` | Any string is accepted; `WHERE allocation_status IN ('RESERVED','OCCUPIED')` silently skips rows, so an occupied slot reads as free |
| `slot_allocations.allocation_mode` | present, `NOT NULL` | column does not exist | inserts written against canonical fail, and vice versa |
| Structure-safety `live` predicate (`reservations`) | `05.6` uses `CHECKED_IN`, omits `ALLOCATED` | `PENDING_PAYMENT, CONFIRMED, ALLOCATED, PARKING` | `CHECKED_IN` never matches (the real terminal state is `PARKING`), and allocated/occupied reservations are treated as not-live, so structure deletion is allowed over them |
| `parking_slots.reservation_state` | absent in `05.1` | nullable projection column | reservation projection cannot be stored |

The authoritative copy of the `live` predicate is now inside
`microservices/03b-reservation-operations-service-db.sql`.

## 4. Related

- Design baseline for the 5x4 slot state model: `docs/03-design/api/3d-digital-twin-api-design.md` section 3.2.
- State and allocation rules: `docs/05-project-management/decision-log/2026-10-25-reservation-allocation-state-clarification.md`.
- Setup walkthrough: `LOCAL-SETUP.md`.
