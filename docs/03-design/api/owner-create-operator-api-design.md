# Operator invitation and activation API design

SPARK-192 / SPARK-191 / SPARK-193 / SPARK-202 · SPARK-296 update, 21 October 2026; **SPARK-237 implementation update, 29 November 2026**. The fixed `SITE_OPERATOR` assignment without a permission array is implemented; activation/simulation extensions remain pending.

Canonical behavior: [FR-AUTH-04/06](../../01-requirements/srs/modules/01-identity-access.md), [UC-AUTH-03](../../01-requirements/use-cases/uc-auth-03.md), [permissions](../../01-requirements/srs/permissions.md), [shared API/auth contract](../../02-architecture/api/v1.1-contracts.md). There is no public Operator self-registration or per-hire Admin review.

## Actor, routes and scopes

| Operation | Established method/path | Required scope and result |
|---|---|---|
| Create invitation | `POST /api/users` | Current approved/provisioned Owner with an active owned tenant (no separate permission code) and explicit eligible lot IDs. Create a pending Operator identity and grants plus email activation delivery. |
| Owner list | `GET /api/operators` | Current Owner action/tenant scope; safe Operator identity, assignments, activation and delivery state. |
| Self assignments | `GET /api/operators/me` | Activated Operator full session; current active lot grants only. |
| Slot-scope lookup | `GET /api/operators/slot-scope?siteId={id}` | Current Operator with an assignment at the site; resolves the lot-scoped operator identity. Role alone grants no scope. |
| Site-scope lookup | `GET /api/operators/site-scope?siteId={id}` | Current Operator with an assignment at the site; returns the assigned identity/tenant scope used by operational reads. |
| Activate | Method/path and schema pending V11-DES-02 | Purpose-bound email activation credential, verified contact and mandatory consented simulation. No ordinary session before completion. |
| Optional password setup | Existing `POST /api/auth/bootstrap-password` is a compatibility reference | Optional password choice during/after activation; final scoped token/activation composition pending V11-DES-02. Password setup cannot substitute for verified contact/simulation. |
| Delivery lookup/retry | `GET /api/auth/deliveries/{id}`, `POST /api/auth/deliveries/{id}/retry` | Original authorized actor plus current action/resource scope; metadata only, retry same delivery. |

Retain `fullName` (1–255), valid normalized `email` (up to 255) and `siteIds` (1–100 distinct nonempty IDs). Reject foreign/nonexistent/ineligible lots atomically, arbitrary role/status/owner injection, wildcard access and duplicate identity races. Server derives Owner and tenant membership; Facility validates site configuration/existence via service contract, not a cross-service database query. Existing per-site differences must follow the separate grant-management contract; new lots are never implicitly added.

The prior Owner-supplied mandatory initial password and credentials-in-email requirement are superseded. The Operator chooses whether to set a password; verified-contact OTP login remains eligible after activation. No plaintext password or activation secret is returned to the inviting Owner.

Implemented invitation fields; activation metadata is still V11-DES-02:

```json
{
  "fullName": "Operator Example",
  "email": "operator@example.test",
  "siteIds": ["22222222-2222-4222-8222-222222222222"]
}
```

The created result contains identity, explicit site grants and separate activation/delivery state. Its account is **pending activation**, never `active` immediately. Exact enum/response additions are design-pending; an invitation `201` is not verified email, completed simulation, delivery or normal login.

**SPARK-237 supersedes the delegated permission codes.** `DEVICE_MANAGE`, `DEVICE_STATUS_VIEW`, `CASH_COLLECT`, `APPEAL_REVIEW` and `SLOT_OVERRIDE` are no longer stored on the Account or the Operator grant: the `accounts.permissions` and `operator_grants.permissions` columns were dropped, and the request rejects a `permissions` member. An assigned Operator is authorized by the current Account and site scope; operational backup marking is a scoped operator action with a reason and audit, and it still does not turn a physical observation into accepted occupancy or bypass dependencies. No Owner tariff/refund/financial configuration or Admin authority is inherited.

## Activation sequence

During mandatory simulation, the fake API returns a GUID substitute tied to the Operator's user identity and User & Access persists the binding, per the [21 October V11-06 clarification](../../05-project-management/decision-log/2026-10-21-vneid-simulation-guid.md). It is a mock identifier, not a government identity number or activation/login credential. API path/property name, other mock fields and repeated-call GUID behavior remain V11-DES-02 design work; verified-contact activation and explicit consent still apply.

```mermaid
flowchart TD
    A[Authorized Owner creates pending Operator and explicit grants] --> B[Activation email queued]
    B -->|Provider failure| C[Record failed delivery; retry same invitation]
    C --> B
    B --> D[Operator follows scoped email activation link]
    D --> E[Verified contact and consented simulated VNeID]
    E -->|Declined or failed simulation| F[Remain pending; no normal access]
    E -->|Successful completion| G[Activate eligible account; password setup optional]
    G --> H[Shared login using verified channel or chosen password]
    H --> I[Required TOTP if enabled, then normal tokens]
```

Expired/consumed/mismatched activation credentials cannot authorize another identity. Retry/activation races produce one logical activation; revoked/disabled invitations cannot be revived by replay. Token hashing, lifetime, storage and renewal are V11-DES-02 security design work; the historical 24-hour password-bootstrap token is not automatically the approved activation TTL.

## Errors and retained history

Preserve validation, authentication, `FORBIDDEN`, `SITE_ACCESS_DENIED`, `EMAIL_EXISTS`, invalid/expired challenge and delivery-not-found outcomes as applicable. New activation/simulation codes and HTTP/envelope details require V11-DES-03/V11-DES-02 agreement. Do not disclose foreign-site details. User-local identity/grants/audit commit atomically; notification failure preserves these records and retry never creates duplicate accounts or grants (D10). Required current-state and scoped-grant checks still apply after activation, including revocation of protected actions/subscriptions.

| Existing decision reference | v1.1 disposition |
|---|---|
| DEC-OPR-01 | Optional password setup retained; no immediate access with an Owner-provided password. |
| DEC-OPR-02 | Historical bootstrap lifetime remains historical evidence; new activation-token contract design-pending. |
| DEC-OPR-03 | Bounded explicit lot **assignment** retained as the fixed `SITE_OPERATOR` Account; the delegable permission array is retired (SPARK-237). No financial/admin inheritance. |
| DEC-OPR-04 | Delivery failure never rolls back committed invitation/account/grants. |
| DEC-OPR-05 | Later assignment/revocation follows its separate scoped contract, not public role management. |

[Pending actions](../../02-architecture/api/v1.1-contracts.md#design-pending-owneraction-register): V11-DES-03/V11-DES-02/V11-DES-04. [New acceptance scenarios](../../04-testing/requirements-traceability/acceptance-scenarios.md) are NOT RUN.
