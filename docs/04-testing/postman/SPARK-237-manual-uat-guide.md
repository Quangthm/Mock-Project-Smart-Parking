# SPARK-237 — Admin access & role auth manual UAT guide

Manual verification guide for SPARK-237: Admin user/account access changes, the retired Operator permission arrays, scoped session revocation, and the central audit projection.

- Branch: `feat/SPARK-237-admin-access-and-role-auth`
- Base commit: `c1343a48`
- Collection: [`SPARK-237-Admin-Access-and-Role-Auth.postman_collection.json`](./SPARK-237-Admin-Access-and-Role-Auth.postman_collection.json)
- Environment template: [`SPARK-237-Local.postman_environment.example.json`](./SPARK-237-Local.postman_environment.example.json)
- Status of this guide: **EXECUTED (local disposable Docker stack, 2026-11-30)** — manual DB migration + read-only verifier PASS, Postman folders 01–06 (46 requests) PASS, and browser FE/BE + SignalR live forced-logout UAT PASS.

> This guide contains no credentials. Replace every `<local-...-password>` placeholder with a value you created yourself in a disposable local environment. Never paste production or shared-environment secrets into Postman.

---

## 0. What this UAT proves

| Claim | Evidence produced here |
| --- | --- |
| Admin lock/disable are independent, audited restrictions | Folder 04 + `user_access_audit_events` rows |
| The retired `{ "status": "locked" }` wire shape is gone | Folder 03 |
| The sole seeded Admin cannot be locked or disabled through the API | Folder 03 |
| Explicit action + mandatory reason + idempotency are enforced | Folders 03 and 04 |
| Revocation is scoped to the user or the single account | Folder 05 + browser SignalR section |
| A revoked session cannot refresh, and rotation is serialized | Folder 05 |
| Operator scope comes from the assigned Account, not a permission array | Folder 06 |
| Audit events reach the central audit service exactly once | Central audit & outbox section |

---

## 1. Database prerequisite (manual, reviewed, not automated)

SPARK-237 adds columns and a table and **drops** the retired permission arrays. This cannot be applied automatically and is not run by this repository's build or tests.

1. **Back up the UserDb** you are about to change. Confirm the backup restores before continuing.
2. Review the migration script end to end: `scripts/database/migrations/20261129_user_admin_access_and_drop_permissions.sql`.
   - It is additive for `users`/`accounts` admin pair columns and `user_access_audit_events`.
   - It backfills legacy `LOCKED`/`INACTIVE` rows into the new admin pair columns and resets their lifecycle status to `ACTIVE`.
   - It **drops** `accounts.permissions`, `operator_grants.permissions` and the three `operator_grants` permission `CHECK` constraints. That step is irreversible for the stored arrays.
   - It runs inside a single transaction with `lock_timeout`/`statement_timeout` and finishes with a fail-closed verification block that raises `SPARK-237 migration verification failed` if the expected end state is not reached.
3. Rehearse on a copy of the database first. Only then apply it to your local instance:

   ```powershell
   psql --dbname="<your-local-userdb-connection>" -v ON_ERROR_STOP=1 `
     -f scripts/database/migrations/20261129_user_admin_access_and_drop_permissions.sql
   ```

4. Run the read-only verifier and require the PASS line:

   ```powershell
   psql --dbname="<your-local-userdb-connection>" -v ON_ERROR_STOP=1 `
     -f scripts/database/test/verify-user-access-schema.sql
   ```

   Expected output ends with:

   ```text
   PASS: canonical User & Access schema, identity workflow, session binding and MassTransit outbox prerequisites verified; no changes made.
   ```

5. If the verifier fails, **stop**. Do not run the Postman collection against a partially migrated database.

> The verifier is strictly read-only (`BEGIN READ ONLY;`). It asserts the admin pair columns, the audit table, the composite `(target_account_id, target_user_id)` foreign key, the partial idempotency unique index, the session-binding trigger, and the **absence** of `accounts.permissions`, `operator_grants.permissions`, `account_roles` and `users.onboarding_complete`.

---

## 2. Prepare the local environment

1. Start the local stack (UserService on `127.0.0.1:5035`, FacilityService on `127.0.0.1:5045`, and the frontend on `127.0.0.1:5173`).
2. In Postman: **Environments → Import** the example file, then create a private copy and fill in real local values.
3. Confirm these actors exist locally:
   - the single seeded **Admin** (`admin@example.test` placeholder);
   - one approved **Owner** with an active owned site;
   - one **Operator** assigned to that site;
   - **Driver A** and **Driver B** as independent users;
   - one **multi-account user** with two Accounts (for example a Driver Account and an Owner Account) that can both sign in.
4. Copy the real GUIDs into `seededAdminUserId`, `driverAUserId`, `siteId`, `lotId` and `slotId`.
5. Run folder **01** first; later folders depend on the collection variables it sets. Note that `idempotencyKey` is disabled by default in the environment template so Folder 04's collection pre-request script can generate it cleanly without Environment-variable shadowing.

> Folder 05 expects `multiAccountAccessToken` to be captured by hand from a browser session for the *sibling* Account before you run "Sibling account unaffected". Sign in to the second Account, copy its access token from the frontend session storage, and paste it into the collection variable. This is the only manual variable.

---

## 3. Postman walkthrough (folders 01–06)

### 01 - Auth & Baseline Logins

Runs five logins plus one `GET /api/auth/me`.

- Every login must return `200` with `success: true` and a string `data.accessToken`.
- `GET /api/auth/me` must return `200` and expose the Admin identity so `adminUserId` is captured.
- If any login fails, fix the local fixtures before continuing; the rest of the run is meaningless otherwise.

### 02 - Admin Directory & Expanded Account View

- **First page** must return `{ items, total, page, pageSize }` with `page = 1` and `pageSize = 20`.
- **`status=disabled`** must only return rows whose effective status is `disabled` (admin-disabled users and accounts).
- **Search + `role=driver`** must return only users whose `roles` include `driver`, and captures `targetUserId`.
- **Detail** must show the expanded contract: `data.user.accounts[]`, `isAdminLocked`, `isAdminDisabled`, `isProtectedAdmin`, and `loginActivity[].accountId` on every row. No hash, token or refresh material may appear in the body.
- **Unknown user** must return `404` with `code: "USER_NOT_FOUND"`.

### 03 - Input Validation & Sole Admin Protection

All of these must fail **without** changing state:

| Request | Expected |
| --- | --- |
| Legacy body `{ "status": "locked" }` | `400` — unknown members are rejected |
| `{ "action": "LOCK_USER" }` with no reason | `400` |
| `{ "action": "LOCK_USER", "reason": "   " }` | `400`, `code: "VALIDATION_FAILED"` |
| `{ "action": "SUSPEND_USER", ... }` | `400` |
| `Idempotency-Key` header ≠ body `idempotencyKey` | `400` |
| PATCH on your own Admin id | `409`, `code: "ADMIN_ACCOUNT_PROTECTED"` |
| PATCH on the seeded Admin id | `409`, `code: "ADMIN_ACCOUNT_PROTECTED"` |
| Directory read as Driver A | `403` |

Confirm in the Admin UI that the target user's status did not change after these requests.

### 04 - 6 Explicit Actions, Independence & Idempotency

Run in order; the requests build on each other.

1. **`LOCK_USER`** → `200`, `status: "locked"`, `isAdminLocked: true`, `isAdminDisabled: false`, `adminLockedReason` populated.
2. **Repeat `LOCK_USER`** → `409`, `code: "INVALID_STATUS_TRANSITION"` ("User is already locked.").
3. **Idempotent replay** — the pre-request script generates one key; the request sends it as both header and body. First call → `200` and the user becomes `active`.
4. **Replay the identical request** → `200` with the same result and **no second audit row** (verify in the Central audit section).
5. **Same key, different reason** → `409`, `code: "IDEMPOTENCY_CONFLICT"`.
6. **`DISABLE_USER`** → `200`, `status: "disabled"`, `isAdminDisabled: true`, `isAdminLocked: false`.
7. **Independence check** → the detail read must still show `isAdminLocked: false` and every Account `isAdminDisabled: false`. Disabling a user must not lock it and must not disable its Accounts.
8. **`RE_ENABLE_USER`** → `200`, `status: "active"`, `isAdminDisabled: false`.
9. **`DISABLE_ACCOUNT`** → only the targeted Account gets `isAdminDisabled: true` (with `adminDisabledReason` populated); lifecycle `account.status` remains `"active"` and the User stays `"active"`.
10. **`RE_ENABLE_ACCOUNT`** → the same Account returns to `active` with `isAdminDisabled: false`.

Every successful mutation must be followed by a new `user_access_audit_events` row with the trimmed reason, actor, scope and action.

### 05 - Scoped Session Revocation & Refresh Serialization

Folder 05 starts with `Login - Driver A (fresh session)` (because Folder 04 revoked Driver A's initial session) and ends with `Admin unlocks Driver A (cleanup)` (46 requests total across Folders 01–06).

1. **Login - Driver A (fresh session)** → `200`; captures a fresh active session for Driver A.
2. **Driver A refresh baseline** → `200`; the returned refresh token must differ from the one sent.
3. **Admin locks Driver A** → `200`, `status: "locked"`.
4. **Driver A protected request** with the old access token → `401`.
5. **Driver A refresh** with the rotated refresh token → `401`.
6. **Driver A login** while locked → `401` or `403`, and **no** `accessToken` in the body.
7. **Sibling account** (the second Account of the multi-account user) → `200`. Disabling or locking one Account/user must not evict an unrelated Account session.
8. **Refresh serialization** — the first rotation succeeds and stashes the pre-rotation token; replaying that old token → `401` with no new tokens. This proves rotation is atomic and reuse-protected.
9. **Admin unlocks Driver A (cleanup)** → `200`, `status: "active"`, `isAdminLocked: false`.

### 06 - Retired Permission Arrays & Huong 1A Verification

1. **Create Operator with `permissions`** → `400`. `CreateOperatorDto` disallows unmapped members, so the retired field is a hard failure, not a silently ignored extra.
2. **Create Operator with only `fullName`, `email`, `siteIds`** → `201`, and the response must **not** contain a `permissions` property.
3. **`GET /api/operators/site-scope?siteId=…`** as the Operator → `200` with the unwrapped `{ userId, tenantIds }` shape (no `success` envelope) and no permission array.
4. **`GET /api/operators/slot-scope?siteId=…`** → same unwrapped scope shape, resolved from the assigned Account.
5. **Operator marks a slot as backup with a reason** on FacilityService → `200`/`201`/`204`.
6. **Same call with an empty reason** → `400`; the validator requires a non-empty reason.
7. **ManagedUser detail** must contain no `"permissions"` key, and every Account must expose a string `roleCode` (fixed assignment).

---

## 4. Browser UAT — live forced logout over SignalR

This half cannot be automated in Postman because it needs a real browser session on `/hubs/access`.

### 4.1 Setup

1. Sign in as the target Driver in **Browser A**. Leave the app open on a protected page.
2. Open DevTools → **Network**, filter for `hubs/access` (WebSocket) and `api/auth/logout`.
3. In Postman (or a second Admin browser), perform the access change.

### 4.2 Expected results

| Scenario | Browser A expectation |
| --- | --- |
| `LOCK_USER` → `USER_LOCKED` | The socket receives `AccessRevoked` with `reasonCode: "USER_LOCKED"`, `scope: "USER"`, `occurredAtUtc`; the app returns to the sign-in screen with a readable "locked" message. |
| `DISABLE_USER` → `USER_DISABLED` | Same live redirect with a "disabled" message. |
| `DISABLE_ACCOUNT` → `ACCOUNT_DISABLED` | Only the browser session bound to that Account is signed out. |
| Sibling Account of the same user | Its session stays signed in and keeps working. |
| Network tab | **ZERO** requests to `/api/auth/logout`. The client must not call logout after a server-forced revocation. |
| Refresh attempt after revocation | `401`; no silent re-authentication. |
| Missed SignalR message | If the socket was disconnected, the next protected request or refresh must fail with `401` and the app must fall back to the sign-in screen without waiting for an event. |

### 4.3 Explicitly out of scope

- No audit-log submit endpoint is called by the frontend.
- No role or permission editor exists in the UI; role assignment stays server-owned.
- The frontend must not fabricate a logout request to "clean up" a revoked session.

---

## 5. Central audit & outbox UAT

### 5.1 Warning — messaging delivery is off by default

`compose.app.yml` defaults the outbox delivery flag to `false`:

```yaml
Messaging__Enabled: ${SMARTPARK_MESSAGING_ENABLED:-false}
Messaging__OutboxDeliveryEnabled: "${Messaging__OutboxDeliveryEnabled:-false}"
```

With those defaults, `user_access_audit_events` and `"OutboxMessage"` still receive rows, but **nothing is delivered to RabbitMQ or the Notification & Audit service**. That is expected, not a bug.

To exercise the projection end to end, set both flags to `true` for UserService (and `Messaging__OutboxDeliveryEnabled: "true"` for FacilityService), with RabbitMQ reachable, then restart the services.

### 5.2 Read-only checks (UserDb)

```sql
-- 1. The access change itself
SELECT event_id, actor_role, scope, action, reason,
       target_user_id, target_account_id, revoked_session_count, occurred_at
FROM user_access_audit_events
ORDER BY occurred_at DESC
LIMIT 20;

-- 2. The paired restriction columns agree with the audit action
SELECT id, status, admin_locked_at, admin_locked_reason,
       admin_disabled_at, admin_disabled_reason
FROM users
WHERE id = '<target-user-id>';

-- 3. The outbox row that will carry the projection
SELECT "MessageId", "MessageType", "SentTime"
FROM "OutboxMessage"
ORDER BY "SentTime" DESC
LIMIT 20;

-- 4. Idempotency: one row per (actor, key)
SELECT actor_user_id, idempotency_key, count(*)
FROM user_access_audit_events
WHERE idempotency_key IS NOT NULL
GROUP BY actor_user_id, idempotency_key
HAVING count(*) > 1;   -- must return zero rows
```

### 5.3 Read-only checks (Notification & Audit Db)

```sql
SELECT id, event_id, originating_service, action, resource_type, resource_id, occurred_at
FROM central_audit_projections
ORDER BY occurred_at DESC
LIMIT 20;
```

### 5.4 Dedupe expectation

`MassTransitEventPublisher` sets the outbox `MessageId` to the audit `EventId`. The consumer records the projection once; a redelivered message logs `Consumer acknowledged duplicate audit event … without error` and does not create a second `central_audit_projections` row.

Re-run the same idempotent `UNLOCK_USER` request from folder 04 and confirm:

- `user_access_audit_events` still has exactly one row for that `(actor_user_id, idempotency_key)`;
- `central_audit_projections` still has exactly one row for that `event_id`.

### 5.5 Privacy

- Never select `password_hash`, token hashes or refresh material.
- The audit `details` JSONB intentionally stores scope, target ids, reason, prior/resulting state, revoked session count and correlation id — nothing else.
- Do not paste audit rows containing real reasons into tickets, chat or reports.

---

## 6. Result recording

Record, per scenario: `PASS`, `FAIL (with the actual response)`, `SKIPPED (with the reason)` or `NOT RUN`.

Do not mark any scenario `PASS` without an observed response or database row. Scenarios that require Postgres, RabbitMQ, the browser socket or the manual migration must be reported honestly as `SKIPPED`/`NOT RUN` when that dependency is unavailable.
