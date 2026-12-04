# Session Review — 2026-11-29 (Completed 2026-11-30)

SPARK-237 — Admin access & role auth (final documentation, verification, and UAT completion).

---

## 1. Session Information

| Field | Value |
| --- | --- |
| Ticket | SPARK-237 |
| Branch | `feat/SPARK-237-admin-access-and-role-auth` |
| Base commit | `c1343a48` |
| Session date | 2026-11-29 (Updated: 2026-11-30) |
| Status | **Completed** |
| Slice | S1–S6 + Post-S6 Live Verification & Hardening |
| Database | Local `smartpark_user` migrated via `20261129_user_admin_access_and_drop_permissions.sql` and verified **PASS** by read-only `verify-user-access-schema.sql`. |

---

## 2. Objectives

1. Align the nine canonical documentation files with the **implemented** SPARK-237 behaviour, removing every stale claim that `accounts.permissions` or `operator_grants.permissions` still exists.
2. Publish and verify a runnable Postman collection (six folders) plus a local environment template containing no secrets.
3. Publish and execute a manual UAT guide covering the database prerequisite, the Postman walkthrough, browser SignalR forced-logout behaviour and the central audit/outbox path.
4. Record decisions, slices, traceability and verified test results in this session log before committing, merging/checking conflicts with `develop`, and opening the Pull Request.

---

## 3. Work Completed

### 3.1 Canonical documentation alignment (9 files)

| File | Change |
| --- | --- |
| `docs/02-architecture/database/drawdb-schema.sql` | Snapshot refreshed: `roles` moved before `accounts`; `accounts.role_code` added; both `status` CHECKs extended to the canonical value sets; `access_version`, `email_verified_at`, `phone_verified_at`, four `admin_*` columns and two pair CHECKs added to `users`; `admin_disabled_at`/`admin_disabled_reason`, `AK_accounts_id_user_id` and the pair CHECK added to `accounts`; obsolete `account_roles` removed; `operator_grants.permissions` and its three CHECKs removed; full `user_access_audit_events` table with three indexes added. Banner now states the file is still not executable truth and points at the runtime DDL plus the manual migration. |
| `docs/02-architecture/database/data-dictionary.md` | `users`/`accounts`/`operator_grants` rows corrected; new `user_access_audit_events` row; permission-array retirement paragraph; `/hubs/access` + audit outbox note; §9 v1.1 mapping updated. |
| `docs/02-architecture/database/microservices/01-user-access-service-db-docs.md` | Vietnamese service DB doc: deployment-status row, §2.3/§2.4 user admin columns + CHECKs + index, §4.3 account admin columns with `~~permissions~~` struck through, §3.4 account constraints, §6 retirement paragraph, §10 retitled and rewritten as provenance-only with the three `chk_operator_permissions_*` rows removed, new §10A for `user_access_audit_events`, §15 relationship diagram extended. |
| `docs/02-architecture/api/admin-user-management.md` | Rewritten as the current implementation contract: four routes, six explicit actions, mandatory reason, idempotency, sole-Admin/self protection, audit + outbox, SignalR revocation, error table. |
| `docs/03-design/api/admin-manage-users-api-design.md` | Design doc moved from "pending V11-DES-11" to implemented: action/reason contract, account-status route, expanded `ManagedUser`, no `ACCOUNT_ADMIN` permission. |
| `docs/02-architecture/api/operator-provisioning.md` | Rewritten: request/response are `fullName` + `email` + `siteIds` only, `permissions` explicitly rejected, scope from assigned Account, FE form sends three fields. |
| `docs/03-design/api/owner-create-operator-api-design.md` | Fixed `SITE_OPERATOR` assignment; `OPERATOR_MANAGE` and the delegable permission array removed; DEC-OPR-03 rewritten. |
| `docs/02-architecture/api/v1.1-contracts.md` | V11-DES-11 marked implemented; new "Administrative access changes (SPARK-237, implemented)" section covering routes, retirement, audit/outbox and the `Messaging__OutboxDeliveryEnabled=false` default. |
| `docs/03-design/api/parking-structure-api-design.md` | Backup/mark-backup authorization moved from `SLOT_OVERRIDE`/`BACKUP_*` to Owner action scope or assigned Operator site scope; DEC-LOT-04 rewritten. |

### 3.2 Postman and UAT assets (3 files)

| File | Content |
| --- | --- |
| `docs/04-testing/postman/SPARK-237-Admin-Access-and-Role-Auth.postman_collection.json` | Postman v2.1 collection, 6 folders, 46 requests (46 test scripts + pre-request scripts). Every request carries `pm.test` assertions; collection variables start empty and capture runtime tokens/IDs; no token, password or GUID secret is embedded. Post-UAT updates: capture `candidate.userId \|\| candidate.id`, align `DISABLE_ACCOUNT` assertion to `status: 'active'` + `isAdminDisabled: true`, and add fresh Driver A login + unlock cleanup in Folder 05. |
| `docs/04-testing/postman/SPARK-237-Local.postman_environment.example.json` | 24 placeholder values. `userBaseUrl = http://localhost:5035`, `facilityBaseUrl = http://localhost:5045`; passwords are `<local-...-password>` placeholders typed as `secret`; `idempotencyKey` disabled by default (`enabled: false`) so Folder 04 pre-request scripts do not get shadowed. |
| `docs/04-testing/postman/SPARK-237-manual-uat-guide.md` | DB prerequisite (backup → review → apply → read-only verifier PASS), folders 01–06 walkthrough with expected codes, browser SignalR forced-logout matrix (`USER_LOCKED`/`USER_DISABLED`/`ACCOUNT_DISABLED`, sibling Account unaffected, zero `/api/auth/logout`), central audit/outbox UAT with the delivery-disabled warning and read-only SQL. |

### 3.3 Slice inventory (S1–S6 + Post-S6 Hardening)

| Slice | Scope |
| --- | --- |
| S1 | Canonical runtime DDL (`01-user-access-service-db.sql`, `user_access_audit_events`, 6 `admin_*` columns, drop permission arrays), additive manual migration (`20261129_user_admin_access_and_drop_permissions.sql`), read-only schema verifier (`AND i.indexprs IS NULL`), seed/test script cleanup. |
| S2 | Complete removal of `accounts.permissions` and `operator_grants.permissions` across `UserService`, `FacilityService`, `OperationService`, and `PaymentService` (plus tests), extract-when-touched 1-type-per-file splits, and Hướng 1A `MarkBackup` ownership alignment. |
| S3 | UserService Admin directory (`accounts[]`, separate restriction flags, `IsProtectedAdmin`), 6 explicit actions (`V11-DES-11`), mandatory `reason`, sole-Admin protection, DB-backed idempotency + originating `user_access_audit_events`, User/Account scoped session revocation, unified auth eligibility gates, and Login/Refresh/Admin lock-order serialization (`users` → `accounts` → `user_refresh_tokens`). |
| S4 | Access revocation & Central Audit Outbox: `UserAccessHub` (`/hubs/access`) `user:{id}`/`account:{id}` targeting, post-commit best-effort `SignalRAccessRevocationNotifier` (`AccessRevoked`), `AuditProjectionEvent` published via scoped EF Outbox sharing stable `EventId`, and `NotificationAuditService` `AuditProjectionConsumer` dedupe tests. |
| S5 | Frontend: Admin user management (expanded accounts, 6 explicit actions, mandatory reason + reset on `selectedId` change, protected Admin lockouts), `USER_DISABLED` forced logout without `/api/auth/logout`, Sign-In error mapping, Owner/Operator permission cleanup (`LotStatus`, `SlotManagement`, `CreateOperatorForm`), and frontend tests. |
| S6 | Documentation slice: 9 canonical docs, 3 Postman/UAT assets, this session log. |
| Post-S6 Live Verification & Hardening | Fixed 5 production bugs & test/Postman defects uncovered by live PostgreSQL & Postman UAT: preserved `OperatorActivation.RequireVerification(user)` on `UNLOCK_USER`/`RE_ENABLE_USER` in `UserManagementService.cs`; added `.HasDefaultValueSql("CURRENT_TIMESTAMP")` on `AuthSession.LastRefreshedAt` in `AppDbContext.cs`; registered `("MFA_INVALID", 401)` in `ApiExceptionMapper.cs`; aligned `MultipartBodyLengthLimit` in `MediaImagesController.cs` and honored `[RequestSizeLimit]` endpoint metadata in `Program.cs`; disabled Turnstile by default in `UserServiceDatabaseFixture.cs`; and aligned `UserManagementTests.cs`, `AuthorizationPersistenceTests.cs`, `IdentityRegressionTests.cs`, `IdentityAccessHardeningTests.cs`, `ProfileOutboxTests.cs`, `IdentitySchemaTests.cs`, plus Postman scripts. |

---

## 4. Technical Decisions

### 4.1 Session decisions D01–D05

| ID | Decision |
| --- | --- |
| D01 | Disable is reversible only through an **explicit** `RE_ENABLE_USER` / `RE_ENABLE_ACCOUNT` action with a mandatory reason. A bare `status: active` never means "re-enable everything". |
| D02 | The single seeded Admin is protected at the application level: no Admin can lock, disable or delete that identity, and self-targeting is rejected. |
| D03 | Administrative lock/disable is stored in dedicated `admin_*` pair columns, independent of the lifecycle `status`, with a CHECK that both halves of a pair are present and the reason is non-blank. |
| D04 | The wire contract is an explicit action discriminator plus a mandatory trimmed reason; unknown members are rejected (`JsonUnmappedMemberHandling.Disallow`), so the retired `{ "status": "locked" }` shape fails loudly. |
| D05 | Idempotency is a fingerprint of `scope|userId|accountId|action|reason`. Header and body keys must match when both are supplied; the same key with a different fingerprint is `IDEMPOTENCY_CONFLICT`. |

### 4.2 Retained decision references

| Reference | Disposition in this slice |
| --- | --- |
| DEC-ADM-01 | Lock and disable are distinct restrictions; disable is reversible only by explicit re-enable. Implemented and documented. |
| DEC-ADM-02 | Sole seeded Admin protected; ordinary own-profile/security changes remain allowed; recovery is a controlled maintainer procedure. |
| DEC-ADM-03 | Admin authority implies no parking/financial operational authority. |
| DEC-ADM-04 | Review and provisioning stay separate from administrative access changes. |
| DEC-ADM-05 | Re-enable requires a reason and removes only the administrative disable. |
| DEC-OPR-03 | Bounded explicit lot **assignment** retained as a fixed `SITE_OPERATOR` Account. The delegable permission array is retired. |
| V11-DES-11 | Implemented by SPARK-237: sole seeded Admin guard, fixed assignments, explicit narrow re-enable with action/reason/idempotency. |

### 4.3 Hướng 1A

Authority derives from fixed role + real tenant/site ownership or active site assignment, never from a stored permission array:

- **Owner scope (Hướng 1A):** Fixed `BUSINESS_OWNER` role + owned tenant via `GET /api/auth/owner-scope` (no `?permission=` query parameter) authorizes structural operations, backup policy configuration, and Owner structural `MarkBackupCommand` / `batch markBackup` / structure `operations`.
- **Operator scope:** `GET /api/operators/site-scope?siteId=` and `GET /api/operators/slot-scope?siteId=` authorize an active assigned `SITE_OPERATOR` Account (`operator_grants` provenance + active site) and return the unwrapped `IdentityScope { userId, tenantIds }` shape. Operational slot backup routes (`POST/DELETE /api/parking-lots/{id}/slots/{slotId}/backup`) remain restricted to assigned `SITE_OPERATOR` (Owner returns `403`); the former `SLOT_OVERRIDE`, `BACKUP_MARK`, `BACKUP_CONFIGURE`, `PARKING_MANAGE`, `OPERATOR_MANAGE`, and `ACCOUNT_ADMIN` codes are retired.
- The JWT role alone grants no site access; every request-time or operational mutation re-checks authoritative DB state.

---

## 5. Issues and Blockers (Resolved / Remaining Notes)

| Item | Status | Note |
| --- | --- | --- |
| Live DB migration + schema verifier | **Resolved / PASS** | Executed `20261129_user_admin_access_and_drop_permissions.sql` and read-only `verify-user-access-schema.sql` against local `smartpark_user`; verifier reported `PASS`. Shared/staging/production environments still require the manual pre-deployment step. |
| Postgres-dependent backend tests | **Resolved / PASS** | `.\scripts\test-backend.ps1 -Mode Postgres -NoBuild` passed **95/95** (`0` failed, `0` skipped) after post-S6 fixes. |
| RabbitMQ-dependent projection tests | **Resolved / PASS** | `.\scripts\test-backend.ps1 -Mode PostgresRabbitMQ -NoBuild` passed **2/2** (`0` failed, `0` skipped). Note: `compose.app.yml` keeps `Messaging__OutboxDeliveryEnabled=false` by default in non-broker runs. |
| Offline `-Mode Offline` 56 skipped tests | **Pre-existing outside SPARK-237** | `test-backend.ps1 -Mode Offline` ran 2,064 tests with `0` failures and reported 56 pre-existing DB-dependent tests in Operation/Payment/Facility/Vehicle missing `[Trait("Category", "Postgres")]`; left untouched outside SPARK-237 scope. |
| Postman + Browser SignalR UAT | **Resolved / PASS** | Postman folders 01–06 + FE/BE localhost + live SignalR `/hubs/access` UAT completed cleanly. (Postman's optional `Sibling account` request needs a manually captured `multiAccountAccessToken`; same-user multi-account isolation is verified by real-Postgres `UserManagementTests`.) |

---

## 6. Validation Results

Run from the repository root (updated with 2026-11-30 post-fix & local UAT runs):

| # | Command / Check | Result |
| --- | --- | --- |
| 1 | `dotnet build SmartParking.slnx -c Release --no-restore --nologo --disable-build-servers -m:1` | **PASS** — 0 errors, 31 warnings (pre-existing NuGet/test advisories). |
| 2 | `.\scripts\test-backend.ps1 -Mode Postgres -NoBuild` | **PASS** — **95/95** passed (`68/68 UserService.Tests` + `27/27 FacilityService.Tests`), 0 failed, 0 skipped. |
| 3 | `.\scripts\test-backend.ps1 -Mode PostgresRabbitMQ -NoBuild` | **PASS** — **2/2** passed (`IdentityMessagingTests` + `ProfileOutboxTests`), 0 failed, 0 skipped. |
| 4 | `dotnet test tests/Services/SmartParking.UserService.Tests/SmartParking.UserService.Tests.csproj -c Release --no-build --nologo --filter "Category!=Postgres&Category!=PostgresRabbitMQ"` | **PASS** — **443/443** passed, 0 failed, 0 skipped. |
| 5 | `dotnet test scripts/architecture/SmartParking.Architecture.Tests/SmartParking.Architecture.Tests.csproj -c Release --no-build --nologo --filter "Category=Architecture"` | **PASS** — **12/12** passed, 0 failed, 0 skipped. |
| 6 | `dotnet test tests/Services/SmartParking.NotificationAuditService.Tests/... --no-build --nologo` | **PASS** — **255/255** passed, 0 failed, 0 skipped. |
| 7 | `dotnet test` solution offline suites (`UserService`, `FacilityService`, `OperationService`, `PaymentService`, `NotificationAuditService`) | **PASS** — **2,064/2,064** executed passed, **0 failed** (56 pre-existing untagged DB tests skipped). |
| 8 | `npm --prefix FE run build` & `node --test tests/frontend/*.test.cjs` | **PASS** — Vite build succeeded; frontend test suite **356/356** passed, 0 failed. |
| 9 | Manual DB migration + `verify-user-access-schema.sql` on local `smartpark_user` | **PASS** — read-only verifier reported `PASS`. |
| 10 | Manual Postman Folders 01–06 (46 requests) + FE/BE localhost + SignalR `/hubs/access` UAT | **PASS** — confirmed admin restrictions, idempotency, Hướng 1A, and live forced-logout without `/api/auth/logout`. |

---

## 7. Acceptance Traceability

> The canonical AC wording is owned by the SPARK-237 task brief. This matrix maps each ID to the evidence artifact produced and verified by this ticket.

| AC | Evidence theme | Artifact | Status |
| --- | --- | --- | --- |
| AC-01 | Admin directory listing, filters and paging | `UsersController` + Postman folder 02; `UserManagementTests` | **PASS** (automated + local UAT) |
| AC-02 | Expanded user detail (accounts, admin flags, login activity) | `ManagedUserDto`/`ManagedAccountDto` + Postman folder 02 | **PASS** (automated + local UAT) |
| AC-03 | Explicit action + mandatory reason contract | `UserStatusActionRequest` + Postman folder 03 | **PASS** (automated + local UAT) |
| AC-04 | Administrative lock/unlock with session revocation | `UserManagementService` + Postman folders 04/05 | **PASS** (automated + local UAT) |
| AC-05 | Disable/re-enable independence from lock | Pair columns + Postman folder 04 independence checks | **PASS** (automated + local UAT) |
| AC-06 | Account-scoped disable and scoped revocation | `SetAccountStatusAsync` + `UserManagementTests` + Postman folder 05 | **PASS** (automated + local UAT) |
| AC-07 | Sole seeded Admin and self-target protection | `IsProtectedAdmin` guard + Postman folder 03 | **PASS** (automated + local UAT) |
| AC-08 | Idempotent replay and conflict detection | Fingerprint + partial unique index + Postman folder 04 | **PASS** (automated + local UAT) |
| AC-09 | Audit record and central projection | `user_access_audit_events`, `AuditProjectionEvent`, consumer dedupe | **PASS** (automated PostgresRabbitMQ + NotificationAuditService tests + local UAT) |
| AC-10 | Retired permission arrays | DDL/migration drops + `CreateOperatorDto` rejection + Postman folder 06 | **PASS** (automated + local UAT) |
| AC-140 | Operator site scope from assignment (Hướng 1A) | `site-scope`/`slot-scope` + Postman folder 06 | **PASS** (automated + local UAT) |
| AC-141 | Backup authorization by site scope with reason | `MarkOperationalBackupCommand` + Postman folder 06 | **PASS** (automated + local UAT) |
| AC-142 | Frontend forced-revocation handling without client logout | `accessRealtime` + 356 frontend tests + Browser SignalR UAT | **PASS** (automated + local UAT) |

---

## 8. Context for Next Session / Deployment

- The six explicit actions are `LOCK_USER`, `UNLOCK_USER`, `DISABLE_USER`, `RE_ENABLE_USER`, `DISABLE_ACCOUNT`, `RE_ENABLE_ACCOUNT`. There is no `{ status }` PATCH shape and no `disabled`/`suspended` free-text status.
- Administrative state lives in `admin_locked_at`/`admin_locked_reason` and `admin_disabled_at`/`admin_disabled_reason`; `users.status`/`accounts.status` remain lifecycle values.
- `accounts.role_code` is the fixed assignment; `operator_grants` holds provenance only (`account_id`, `created_by`, `created_at`).
- `user_access_audit_events` is the authoritative admin-action record; the projection reaches the Notification & Audit service through MassTransit outbox with `MessageId = EventId`.
- Before deploying to any existing shared/staging/production database, back up `UserDb`, apply `scripts/database/migrations/20261129_user_admin_access_and_drop_permissions.sql`, and require `PASS` from `scripts/database/test/verify-user-access-schema.sql`. Fresh databases use `scripts/database/microservices/01-user-access-service-db.sql` directly.
