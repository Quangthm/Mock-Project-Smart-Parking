# Driver Parking History — API Design

| Metadata | Value |
| --- | --- |
| Status | IMPLEMENTED |
| Contract version / date | 2.0 / 2026-12-02 |
| Owning services | UserService (Driver access, registration facts, pagination); OperationService (session matching) |
| Jira | SPARK-241 |
| Implementation status | Source implemented; focused automated verification described below |

## Overview

Driver history is composed server-side. The Driver frontend sends the Driver JWT and search options to UserService. UserService authenticates the Driver, resolves the current trusted AccountId, validates selected vehicles against that Account, reads authoritative registration periods, and makes one authenticated request to OperationService. OperationService matches sessions and returns unpaginated, Driver-safe rows. UserService sorts and paginates the result.

## Public UserService API

### `POST /api/me/parking-sessions/search`

| Item | Contract |
| --- | --- |
| Authentication | Driver Bearer JWT; route requires the `driver` role |
| Account scope | Resolved from the authenticated actor and current account authorization. `accountId` is not accepted from the request body. |
| Request content type | `application/json` |
| Pagination owner | UserService |

#### Request

```json
{
  "vehicleIds": ["60000000-0000-0000-0000-000000000001"],
  "status": "ALL",
  "page": 1,
  "pageSize": 20
}
```

| Field | Type | Meaning |
| --- | --- | --- |
| `vehicleIds` | array of UUIDs or `null` | Omitted/null includes all applicable registration periods owned by the authenticated Account. An explicit selection must contain only vehicles owned by that Account. An empty array selects no vehicle-derived periods but still permits independently Account-owned reservation history. |
| `status` | string or `null` | `ALL` (default), `ACTIVE`, `COMPLETED`, `PARKING`, or `PENDING_PAYMENT`. |
| `page` | integer | 1-based page number; default `1`. Must be at least `1`. |
| `pageSize` | integer | Default `20`; range `1`–`100`. |

UserService rejects unavailable/foreign selected VehicleIds without returning ownership details. It rejects ambiguous history when a registration period overlaps another Account's period for the same canonical plate; this identity check is global by canonical plate and is not bypassed by a vehicle-category discrepancy. Intervals use strict half-open boundaries: a session entry must be later than `registeredAt` and earlier than `removedAt`, when present. Non-overlapping historical periods remain eligible.

#### Success response

```json
{
  "success": true,
  "data": {
    "items": [
      {
        "id": "50000000-0000-0000-0000-000000000001",
        "reservationId": null,
        "siteId": "30000000-0000-0000-0000-000000000001",
        "plate": "51A12345",
        "vehicleType": "CAR",
        "classification": "WALK_IN",
        "entryTime": "2026-11-09T08:30:00Z",
        "exitTime": null,
        "status": "ACTIVE",
        "duration": null
      }
    ],
    "page": 1,
    "pageSize": 20,
    "totalCount": 1,
    "hasMore": false
  }
}
```

The public item does not include AccountId, tenant identifiers, images, slot details, or other internal persistence fields.

#### Errors

Errors use the UserService error envelope. Relevant outcomes include:

- `401` for missing/invalid Driver authentication.
- `400` for invalid page, page size, status, or excessive vehicle selection.
- `404` when a selected VehicleId is not available to the authenticated Account.
- `409` for invalid/ambiguous registration history or excessive available history periods.
- `502`/`503` when OperationService is unavailable or returns an invalid/failing response; dependency failure is not returned as empty history.

## Protected internal OperationService API

### `POST /internal/parking-sessions/history:read`

This endpoint is called only by UserService. It requires the dedicated service-JWT authentication policy, not the legacy shared service key.

#### Request

```json
{
  "accountId": "10000000-0000-0000-0000-000000000001",
  "status": "ALL",
  "vehicles": [
    {
      "vehicleId": "60000000-0000-0000-0000-000000000001",
      "canonicalPlate": "51A12345",
      "vehicleType": "CAR",
      "registeredAt": "2025-01-02T03:04:05Z",
      "removedAt": null
    }
  ]
}
```

`accountId` and vehicle registration facts are authoritative UserService values. The internal endpoint returns a raw JSON array of matching session rows; it does not paginate.

#### Matching and precedence

1. Reservation-linked sessions are matched through an authoritative reservation whose AccountId, TenantId, and SiteId agree with the session. A contradictory non-null session AccountId is excluded. Reservation ownership takes precedence; reservation sessions do not need a vehicle registration match.
2. Vehicle-derived walk-in sessions must have no ReservationId and no AccountId, and must match the registration period's canonical plate and vehicle type. The entry timestamp must be strictly inside the registration period.
3. Session IDs are deduplicated and results are ordered newest first. OperationService enforces a 5,000-candidate ceiling by failing explicitly if more candidates exist; it does not silently truncate.

The internal response contains only the fields needed by UserService to construct Driver history items: parking-session ID, site ID, recorded plate, vehicle type, classification, reservation ID, entry/exit timestamps, and status.

## Service authentication and configuration

The UserService token is signed with RS256 and a private RSA key of at least 2048 bits. OperationService validates the signature, issuer, audience, lifetime, and permission on the dedicated scheme:

| Claim/configuration | Required value |
| --- | --- |
| Issuer | `SmartParking.UserService` |
| Audience | `SmartParking.OperationService` |
| `sub` | `SmartParking.UserService` |
| `sender` | `SmartParking.UserService` |
| `permission` | `parking-sessions:history:read` |
| Lifetime | 1 minute (issuer); 5-second validation clock skew |
| Algorithm | `RS256` |

There is no `ParkingHistoryIntegration:Enabled` switch. UserService requires its independent history signing key through `ParkingHistoryIntegration:UserServicePrivateKeyPath` or `ParkingHistoryIntegration:UserServicePrivateKeyPem`; OperationService requires the matching public trust through `ParkingHistoryIntegration:UserServicePublicKeyPath` or `ParkingHistoryIntegration:UserServicePublicKeyPem`. `Services:Reservation` remains the OperationService base URL. Root `.env` paths resolve relative to the repository root; the host runner maps the private setting only to UserService and public setting only to OperationService.

```dotenv
# Independent history-key entries can reuse the existing Driver RSA pair locally.
SMARTPARK_USER_OPERATIONS_PRIVATE_KEY_PATH=.cache/path-to-existing-user-private.pem
SMARTPARK_USER_OPERATIONS_PUBLIC_KEY_PATH=.cache/path-to-matching-user-public.pem
```

For separate signing identities, point those two settings to a different RSA pair without changing `SMARTPARK_JWT_PRIVATE_KEY_FILE`, `SMARTPARK_JWT_PRIVATE_KEY_PEM[_BASE64]` or `SMARTPARK_JWT_KEY_ID`. The app runner automatically mounts only the relevant file read-only: private material to UserService and public verification material to OperationService. Setup syncs the same ownership boundary to user-secrets. Do not distribute the private key to OperationService.

The normal shared service key remains required for unrelated internal endpoints, but cannot authorize the history endpoint. The service JWT is signed, not encrypted: retain the deployment's existing HTTPS/trusted-network transport protections. Missing or invalid history key material fails closed with an explicit dependency/authentication error; unrelated routes remain available. No database recreation is needed for these settings.

## Limits and verification status

- UserService permits at most 100 selected vehicles and rejects more than 100 available registration periods; persistence reads at most 101 to detect overflow.
- OperationService returns all matches up to its explicit 5,000-candidate ceiling and fails when that ceiling is exceeded.
- Focused automated tests cover UserService ownership/orchestration/pagination/dependency behavior and the OperationService authentication pipeline. These tests use fakes or an in-memory HTTP pipeline.
- No real PostgreSQL, Docker, RabbitMQ, shared application stack, or live cross-service deployment was exercised. Database-provider translation of the overlap query and deployment key provisioning remain acceptance prerequisites.
