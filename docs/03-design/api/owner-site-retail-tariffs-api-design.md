# Owner Site Retail Parking Tariffs — API Design Specification

**3 December 2026 · SPARK-272 configuration cutover.** Discovery reads the effective immutable SITE revision for hourly tariffs and whole-stay estimates. Explicit discoveryEstimate terms take precedence over versioned Owner grace.

> **Status:** `Implemented` (Backend in `PaymentService`; FE wiring pending)  
> **Owning Service:** `SmartParking.PaymentService` (Port `5065`)  
> **Business Rules:** `BR-PAY-01`, `BR-PAY-06`, `UC-POL-01`  
> **Database Tables:** `tariffs`, `policy_revisions` (`scripts/database/microservices/04-payment-pricing-service-db.sql`) — no schema change required

---

## 1. Purpose & Service Ownership

`PaymentService` is the sole authoritative owner of retail (hourly/time-block) parking tariffs (`tariffs` and immutable `policy_revisions` with `policy_type = 'TARIFF'`).

This contract enables a **Parking Lot Owner** to:
1. Read the active and upcoming scheduled retail tariffs for their parking lot (`siteId`), optionally filtered by `vehicleType` or evaluated at a specific timestamp `at`.
2. Create or update a tariff for `(siteId, vehicleType)` with an optional future `effectiveFrom` timestamp, creating an immutable `policy_revisions` record.
3. Inspect the full immutable revision history of a site's tariff for audit and UI timeline display.

Every published revision immediately (or at `effectiveFrom` when scheduled) drives:
- Driver reservation price preview (`POST /api/v1/pricing/reservations/preview`)
- Driver reservation quote (`POST /api/v1/pricing/reservations/quote`, `POST /internal/reservation-quotes/v1`)
- Discovery pricing (`DiscoveryPriceSource`)
- Operator checkout & fee calculation (`POST /api/v1/pricing/calculate`, `POST /api/v1/payments/orders/prepare`)

---

## 2. Authentication & Authorization

All endpoints under `/api/v1/pricing/lots/{siteId}/tariffs` enforce two layers of security:
1. **ASP.NET Core Policy:** `[Authorize(Policy = UserJwtAuthentication.OwnerLotManagementPolicy)]` — requires a valid `UserService` Owner JWT (`Authorization: Bearer <ownerToken>`).
2. **Authoritative Scope Check:** `IOwnerSiteAccessPort.ValidateOwnerSiteAsync(siteId)` validates:
   - The caller's session is active and holds `PARKING_MANAGE` via `UserService` (`GET /api/auth/owner-scope?permission=PARKING_MANAGE`).
   - The target `siteId` exists and belongs to one of the Owner's tenants via `FacilityService`.
   - Failure responses:
     - `401 Unauthorized` (`UNAUTHENTICATED`) — missing, invalid, or revoked token.
     - `403 Forbidden` (`FORBIDDEN_SITE_SCOPE`) — caller lacks `PARKING_MANAGE` or does not own `siteId`.
     - `404 Not Found` (`SITE_NOT_FOUND`) — `siteId` does not exist.

---

## 3. Endpoints

### 3.1. Read Site Tariffs

`GET /api/v1/pricing/lots/{siteId}/tariffs`

**Query Parameters:**
| Parameter | Type | Required | Description |
|---|---|---|---|
| `vehicleType` | `string` | No | Filter by vehicle category: `CAR`, `MOTORCYCLE`, or `OVERSIZED` (case-insensitive). |
| `at` | `DateTimeOffset` (ISO-8601) | No | Evaluation timestamp for resolving `activeRevision` vs. `scheduledRevisions`. Defaults to current UTC time. |

**Response — `200 OK`:**
```json
{
  "success": true,
  "data": {
    "siteId": "b0000000-0000-4000-8000-000000000001",
    "tenantId": "a0000000-0000-4000-8000-000000000001",
    "evaluatedAt": "2026-12-02T15:30:00Z",
    "tariffs": [
      {
        "tariffId": "c0000000-0000-4000-8000-000000000001",
        "siteId": "b0000000-0000-4000-8000-000000000001",
        "tenantId": "a0000000-0000-4000-8000-000000000001",
        "vehicleType": "CAR",
        "name": "SmartPark Demo Car Tariff",
        "activeRevision": {
          "revisionId": "d0000000-0000-4000-8000-000000000001",
          "revisionNumber": 1,
          "effectiveFrom": "2026-12-01T00:00:00Z",
          "effectiveTo": null,
          "freeParkingGraceMinutes": 15,
          "timeZoneId": "Asia/Ho_Chi_Minh",
          "roundingMode": "HALF_UP_THOUSAND",
          "timeBlocks": [
            { "blockCode": "DAY_SHIFT", "startTime": "06:00", "endTime": "18:00", "ratePerHourVnd": 20000 },
            { "blockCode": "NIGHT_SHIFT", "startTime": "18:00", "endTime": "06:00", "ratePerHourVnd": 30000 }
          ],
          "createdBy": "a0000000-0000-4000-8000-000000000001",
          "createdAt": "2026-12-01T00:00:00Z"
        },
        "scheduledRevisions": [],
        "updatedAt": "2026-12-01T00:00:00Z"
      }
    ]
  }
}
```

---

### 3.2. Create or Update Site Tariff (Immutable Revision Append)

`PUT /api/v1/pricing/lots/{siteId}/tariffs/{vehicleType}`

**Path Parameters:**
| Parameter | Type | Required | Description |
|---|---|---|---|
| `siteId` | `GUID` | Yes | Target parking lot ID owned by the caller. |
| `vehicleType` | `string` | Yes | `CAR`, `MOTORCYCLE`, or `OVERSIZED` (case-insensitive). |

**Request Body (`application/json`):**
```json
{
  "name": "SmartPark Demo Car Tariff",
  "freeParkingGraceMinutes": 15,
  "timeZoneId": "Asia/Ho_Chi_Minh",
  "roundingMode": "HALF_UP_THOUSAND",
  "effectiveFrom": null,
  "timeBlocks": [
    { "blockCode": "DAY_SHIFT", "startTime": "06:00", "endTime": "18:00", "ratePerHourVnd": 25000 },
    { "blockCode": "NIGHT_SHIFT", "startTime": "18:00", "endTime": "06:00", "ratePerHourVnd": 35000 }
  ]
}
```

**Field Rules & Defaults:**
| Field | Required | Default | Validation |
|---|---|---|---|
| `name` | No | `"<VEHICLE_TYPE> Tariff"` (new) / unchanged (update) | Max 100 chars. |
| `freeParkingGraceMinutes` | No | `15` (per `BR-PAY-06`) | Integer `>= 0`. |
| `timeZoneId` | No | `"Asia/Ho_Chi_Minh"` | Valid IANA/Windows timezone supported by `ParkingPricingCalculator`. |
| `roundingMode` | No | `"HALF_UP_THOUSAND"` | Valid `MonetaryRoundingMode` (`HALF_UP_THOUSAND`, `HALF_UP_WHOLE_VND`, `CEILING_WHOLE_VND`, `CEILING_THOUSAND`). |
| `effectiveFrom` | No | Immediate (`now` UTC) | ISO-8601 timestamp. Must not be earlier than `now - 1 minute`. Values `> now` schedule a future revision without altering currently active pricing. |
| `timeBlocks` | **Yes** | — | Non-empty list. Each block requires non-empty `blockCode`, valid `HH:mm` `startTime`/`endTime`, `ratePerHourVnd >= 0`. All blocks combined must cover **exactly 24 hours** with **zero gaps** and **zero overlaps** (overnight wrap such as `18:00` → `06:00` and single 24h `00:00` → `00:00` are supported). |

**Response — `200 OK`:**
```json
{
  "success": true,
  "data": {
    "tariffId": "c0000000-0000-4000-8000-000000000001",
    "siteId": "b0000000-0000-4000-8000-000000000001",
    "tenantId": "a0000000-0000-4000-8000-000000000001",
    "vehicleType": "CAR",
    "name": "SmartPark Demo Car Tariff",
    "isScheduled": false,
    "revision": {
      "revisionId": "e1000000-0000-4000-8000-000000000002",
      "revisionNumber": 2,
      "effectiveFrom": "2026-12-02T15:35:00Z",
      "effectiveTo": null,
      "freeParkingGraceMinutes": 15,
      "timeZoneId": "Asia/Ho_Chi_Minh",
      "roundingMode": "HALF_UP_THOUSAND",
      "timeBlocks": [
        { "blockCode": "DAY_SHIFT", "startTime": "06:00", "endTime": "18:00", "ratePerHourVnd": 25000 },
        { "blockCode": "NIGHT_SHIFT", "startTime": "18:00", "endTime": "06:00", "ratePerHourVnd": 35000 }
      ],
      "createdBy": "a0000000-0000-4000-8000-000000000001",
      "createdAt": "2026-12-02T15:35:00Z"
    }
  }
}
```

---

### 3.3. Read Tariff Revision History

`GET /api/v1/pricing/lots/{siteId}/tariffs/{vehicleType}/revisions`

Returns all immutable `policy_revisions` for `(siteId, vehicleType)` ordered by `revisionNumber DESC`. Returns `[]` if no tariff has been configured yet for that vehicle type.

**Response — `200 OK`:**
```json
{
  "success": true,
  "data": [
    {
      "revisionId": "e1000000-0000-4000-8000-000000000002",
      "revisionNumber": 2,
      "effectiveFrom": "2026-12-02T15:35:00Z",
      "effectiveTo": null,
      "freeParkingGraceMinutes": 15,
      "timeZoneId": "Asia/Ho_Chi_Minh",
      "roundingMode": "HALF_UP_THOUSAND",
      "timeBlocks": [
        { "blockCode": "DAY_SHIFT", "startTime": "06:00", "endTime": "18:00", "ratePerHourVnd": 25000 },
        { "blockCode": "NIGHT_SHIFT", "startTime": "18:00", "endTime": "06:00", "ratePerHourVnd": 35000 }
      ],
      "createdBy": "a0000000-0000-4000-8000-000000000001",
      "createdAt": "2026-12-02T15:35:00Z"
    }
  ]
}
```

---

## 4. Versioning & Concurrency Semantics

- **Transactional Locking:** Writes acquire `pg_advisory_xact_lock(hashtextextended('site-tariff:<siteId>:<vehicleType>', 0))` inside a PostgreSQL transaction before computing `max(revision_number) + 1`.
- **Immutability:** Historical `policy_values` JSONB payloads are never overwritten. Updating a tariff closes the preceding open revision (`effective_to = newEffectiveFrom`) and appends a new `PolicyRevision` row.
- **Scheduled Activation (`effectiveFrom > now`):** Does not mutate `tariffs.tariff_rules` or the currently active revision's payload. `TariffPersistenceAdapter`, `ReviewedTariffRepository`, and `DiscoveryPriceSource` all evaluate `EffectiveFrom <= now && (EffectiveTo == null || now < EffectiveTo)`, so the new tariff activates automatically at `effectiveFrom`.

---

## 5. Error Catalogue

| HTTP Status | Error Code | Condition |
|---|---|---|
| `400` | `VALIDATION_ERROR` | Missing `timeBlocks`, `name` > 100 chars, or negative `freeParkingGraceMinutes`. |
| `400` | `UNSUPPORTED_VEHICLE_TYPE` | `vehicleType` is not `CAR`, `MOTORCYCLE`, or `OVERSIZED`. |
| `400` | `INVALID_EFFECTIVE_FROM` | `effectiveFrom` is more than 1 minute in the past. |
| `401` | `UNAUTHENTICATED` | Missing, invalid, or revoked Bearer token. |
| `403` | `FORBIDDEN_SITE_SCOPE` | Caller is not an Owner with `PARKING_MANAGE` or does not own `siteId`. |
| `404` | `SITE_NOT_FOUND` | Target `siteId` does not exist. |
| `409` | `SCHEDULED_REVISION_CONFLICT` | A revision already exists at the exact same `effectiveFrom` timestamp. |
| `409` | `RESOURCE_CONFLICT` | Concurrent unique-index write conflict. |
| `422` | `OVERLAPPING_TIME_BLOCKS` | Two or more `timeBlocks` overlap within the 24-hour day. |
| `422` | `UNCOVERED_TIME_BLOCKS` | `timeBlocks` leave an uncovered gap in the 24-hour day. |
| `422` | `INVALID_TIMEZONE` | Unsupported `timeZoneId`. |
| `422` | `INVALID_PRICING_POLICY` | Invalid `roundingMode`, invalid `HH:mm` time format, empty `blockCode`, or negative `ratePerHourVnd`. |

---

## 6. Frontend Integration Notes (`PolicyDraftEditor.tsx`)

- On modal open: call `GET /api/v1/pricing/lots/{siteId}/tariffs` to hydrate current active + scheduled tariffs for `CAR` and `MOTORCYCLE`.
- On **Save Changes**: send `PUT /api/v1/pricing/lots/{siteId}/tariffs/{vehicleType}` with `timeBlocks` (e.g., `DAY_SHIFT` `06:00`–`18:00` and `NIGHT_SHIFT` `18:00`–`06:00`, or single `ALL_DAY` `00:00`–`00:00`), `freeParkingGraceMinutes`, and optional `effectiveFrom`.
- Display `scheduledRevisions` when `isScheduled === true`, and optionally load full audit history from `GET /api/v1/pricing/lots/{siteId}/tariffs/{vehicleType}/revisions`.
