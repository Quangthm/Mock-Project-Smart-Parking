# Admin user management — implementation contract (SPARK-206, extended by SPARK-237)

> **Current implemented contract**, 29 November 2026. The original SPARK-206 record (6 October 2026) described a single `{ "status": "locked" }` transition and no administrative disable; that shape is superseded below and must not be used by new clients. Design rationale: [Admin user directory and access changes API design](../../03-design/api/admin-manage-users-api-design.md). Pending/retired permission arrays are covered by [v1.1 contracts](v1.1-contracts.md).

All endpoints require a valid Bearer session and current active Admin access, rechecked in UserService on every call. Responses use `{ "success": true, "data": ... }`, are sent with `Cache-Control: no-store`, and never expose password hashes, access tokens, refresh hashes or session identifiers. Deleted users are excluded. `POST /api/users` is the Owner-only Operator invitation route and is not an Admin directory operation.

| Method / path | Input | `data` |
| --- | --- | --- |
| `GET /api/users` | Optional `search` (max 200), `role`, `status`, `page` (default 1), `pageSize` (default 20, max 100) | `{ items: ManagedUser[], total, page, pageSize }` |
| `GET /api/users/{id}` | UUID user ID | `{ user: ManagedUser, loginActivity: LoginActivity[] }` |
| `PATCH /api/users/{id}/status` | `{ action, reason, idempotencyKey? }` plus optional `Idempotency-Key` header | Updated `ManagedUser` |
| `PATCH /api/users/{id}/accounts/{accountId}/status` | `{ action, reason, idempotencyKey? }` plus optional `Idempotency-Key` header | Updated `ManagedAccount` |

Search matches name/email case-insensitively and phone by substring. Role filter: `driver`, `owner`, `operator`, `admin`. Status filter: `active`, `locked`, `disabled`, `pendingVerification`, `pendingApproval`, `rejected`. `locked` and `disabled` are **effective** states: they are true when either the legacy lifecycle column or the SPARK-237 administrative restriction is set. Ordering is full name then ID; pagination is one-based. Filters combine with AND. Unknown body members are rejected (`JsonUnmappedMemberHandling.Disallow`).

`ManagedUser` contains `id`, `fullName`, nullable `email`/`phone`, `roles`, effective `status`, nullable `createdAt`/`lockedUntil`, `isAdminLocked` + nullable `adminLockedAt`/`adminLockedReason`, `isAdminDisabled` + nullable `adminDisabledAt`/`adminDisabledReason`, `isProtectedAdmin`, and `accounts[]`. Each `ManagedAccount` carries `id`, `role`, `roleCode`, `status`, nullable `tenantId`/`siteId`, `isAdminDisabled` + nullable `adminDisabledAt`/`adminDisabledReason`, and `createdAt`. Roles include non-deleted account memberships, including suspended memberships, so pending Owners remain discoverable. Membership listing does not grant access.

`LoginActivity` contains `createdAt`, `expiresAt` (refresh session expiry), `isRevoked` and nullable `accountId`. Detail returns at most the latest 50 persisted successful login sessions, ordered newest first. This is login-session history, not parking/payment/support activity or a complete audit trail of Admin actions. Expired/revoked sessions remain history. Refresh rotates the same session record.

## Access actions

Exactly six explicit actions exist; there is no `{ status }` request and no implicit reactivation.

| Scope | Action | Effect |
| --- | --- | --- |
| User | `LOCK_USER` | Set the administrative lock pair, revoke every current session, bump `access_version` |
| User | `UNLOCK_USER` | Clear the administrative lock pair only; revoked sessions stay revoked |
| User | `DISABLE_USER` | Set the administrative disable pair, revoke every current session, bump `access_version` |
| User | `RE_ENABLE_USER` | Clear the administrative disable pair only |
| Account | `DISABLE_ACCOUNT` | Set the Account disable pair and revoke that Account's sessions only |
| Account | `RE_ENABLE_ACCOUNT` | Clear the Account disable pair only |

- `reason` is mandatory: it is trimmed, must be non-blank and is bounded at 500 characters. `idempotencyKey` is optional and bounded at 128 characters.
- Administrative lock/disable is independent of the authentication lockout (`locked_until`) and of review/provisioning state. Clearing one never clears another, and re-enabling never restores roles, grants, verification or sessions.
- Every change is only allowed for users whose effective status is `active`, `locked` or `disabled`; pending/rejected identities stay in their registration or approval workflow.
- Only the selected restriction may change. A repeat of an already-applied action is rejected as an invalid transition rather than silently succeeding.
- Self changes and any target holding a non-deleted `ADMIN`/`PLATFORM_ADMIN` Account are rejected to protect the sole seeded Admin. This is the operative last-eligible-Admin safeguard.
- Account actions require the Account to belong to the named user and not be soft-deleted; disabling requires an active, not-yet-disabled Account, and re-enabling requires an active, already-disabled Account.

## Idempotency, audit and session enforcement

- A repeated request with the same `Idempotency-Key` (or body `idempotencyKey`) and an identical fingerprint (`scope|userId|accountId|action|reason`) returns the current safe result. Reusing the same key with different input returns `IDEMPOTENCY_CONFLICT`.
- Header and body keys must match when both are supplied; otherwise the request fails validation.
- Target user/Account rows are locked for the transaction, so concurrent changes and login attempts serialize. Status change, audit row and outbox message commit atomically; session revocation is attempted after commit and its failure is logged, never rolled back into the change.
- Each committed change writes a `user_access_audit_events` row (actor, actor role, target, prior/resulting state, reason, correlation and revoked-session count) and publishes an `AuditProjectionEvent` through the scoped MassTransit bus outbox. Notification & Audit deduplicates by `EventId` into `central_audit_projections`.
- A `LOCK_USER`, `DISABLE_USER` or `DISABLE_ACCOUNT` change sends `AccessRevoked` over SignalR `/hubs/access` to the affected user or Account group so connected clients drop the session. The client must not call `/api/auth/logout`; the revoked tokens are already invalid, and the next protected request or refresh fails.

## Errors

| HTTP | Code / case |
| --- | --- |
| 400 | `VALIDATION_FAILED` — invalid filters, paging, action, blank/oversized reason, or mismatched idempotency keys |
| 401 | Invalid, expired, revoked session; locked/deleted actor or changed role claim |
| 403 | `FORBIDDEN` — authenticated non-Admin, or Admin access no longer active |
| 404 | `USER_NOT_FOUND` / `ACCOUNT_NOT_FOUND` for absent, deleted or non-owned targets |
| 409 | `ADMIN_ACCOUNT_PROTECTED`, `INVALID_STATUS_TRANSITION`, `IDEMPOTENCY_CONFLICT` |

Service errors use `{ success: false, code, message }`; framework binding/authorization responses may differ. Messages never disclose foreign site or target details.

## Manual acceptance

Use an active backend Admin account, not the frontend's local fixture. Open Admin dashboard → User management. Search by name/email/phone, filter role/status (including `disabled`) and move across pages. Select an active Driver/Owner/Operator and view real login sessions and Account rows. Lock that user while they are signed in in another browser: the connected tab must be dropped through `/hubs/access` with no logout request, its next protected request and refresh must fail, and a new login must be rejected. Unlock and sign in again: login succeeds; the old tokens remain invalid. Repeat for `DISABLE_USER` and for `DISABLE_ACCOUNT` on one Account, confirming a sibling Account of the same user stays signed in. Pending Owners must still use Applications for review. Attempt a change against the seeded Admin and against your own account: both are rejected. Disconnect the API to check errors/retry; it must not show local users as a fallback.
