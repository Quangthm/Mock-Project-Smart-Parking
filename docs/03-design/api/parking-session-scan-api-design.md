# Parking Session Slot Scan — API Design

> **Physical-writer boundary · 2 December 2026.** Current scan uses the [Operations physical guard and remote Facility claim/release](../../../src/Services/OperationService/SmartParking.OperationService.Application/Usecase/ReservationGate/GateSlotOccupancy.cs). Existing concurrency, authorization and replay behavior applies. Expected allocation is separate from Operations-recorded placement, movement and verified departure. AV-24 is a separately gated Operations-local physical-writer plan preserving physical exclusivity, lifecycle and financial guards. See [canonical availability architecture](../../02-architecture/architecture-decisions/SPARK-272-Availability-Architecture-and-Integration.md) §18.

| Metadata | Value |
| --- | --- |
| Status | Implemented in working tree; contract review pending |
| Contract version / date | v1 / 2026-11-11 |
| Owning service / author | Parking Operations Service / SmartPark |
| Jira design / implementation / verification | User-requested check-in/Space persistence fix / implementation in working tree / tests not run |
| Requirements baseline | Operator check-in/out flow; no separate SRS requirement identified |
| Implementation | `POST /api/parking-sessions/{referenceId}/scan` |

## Overview

Records the parking slot confirmed by an operator scan. Check-in opens the session and attaches any existing reserved allocation. The allocation stays `RESERVED` until the simulated scan. OperationService validates the active session and its site scope, claims the slot through FacilityService, then persists the session location and occupied allocation. A future vehicle simulation can supply the slot to the same scan command.

| Traceability | Reference |
| --- | --- |
| Applicable FR / BR / UC / US | User request on 2026-11-11: check-in photo assignment becomes authoritative only after Space scan; checkout releases the slot |
| Permission / service ownership | OperationService owns parking session/allocation; FacilityService owns physical slot state |
| Approved decisions | Check-in and scan are separate. Verified checkout payment triggers simulated gate departure. |

## API Specification

| Item | Contract |
| --- | --- |
| Method / URL | `POST /api/parking-sessions/{referenceId}/scan?siteId={siteId}` |
| Availability | Implemented in working tree |
| Authentication | Existing operator authentication and site identity resolution through `IOperatorIdentityClient` |
| Freshness / invocation origin | Operator action; scoped by the authenticated operator's accessible site |
| Permission / account state | Operator must have access to the requested site |
| Resource scope | Active session in the operator's tenant and requested site; `referenceId` may be a session ID or reservation ID |
| Content type | `application/json` request and response |
| Headers | Existing operator authorization headers |

### Request sample

```http
POST /api/parking-sessions/2ec41fb8-ccdd-42df-86bd-45799d0dcb51/scan?siteId=693ee998-fb1c-413b-9130-27c983bf9327
Content-Type: application/json

{"slotId":"9b786980-8b81-4537-9603-38cc5fd260c8"}
```

| Field | Location | Type / format | Required / nullable | Constraints and meaning | Example |
| --- | --- | --- | --- | --- | --- |
| `referenceId` | path | UUID | Required | Active session ID or its reservation ID | `2ec41fb8-…` |
| `siteId` | query | UUID | Required | Site in the operator's authorized scope | `693ee998-…` |
| `slotId` | body | UUID | Required | Preferred randomly assigned slot for a walk-in; reservation scans use the reservation's persisted slot | `9b786980-…` |

### Response sample

```json
{
  "success": true,
  "data": {
    "id": "f531d005-1904-43a0-b165-9344442a8b0d",
    "reservationId": null,
    "siteId": "693ee998-fb1c-413b-9130-27c983bf9327",
    "currentSlotId": "9b786980-8b81-4537-9603-38cc5fd260c8",
    "locationScannedAt": "2026-11-11T04:00:00Z",
    "status": "ACTIVE"
  }
}
```

The actual response includes the parking-session history fields returned by `ParkingSessionHistoryEntry`; only fields relevant to slot assignment are shown above.

### Validation and error responses

| HTTP status | Machine code | Trigger | Client recovery |
| --- | --- | --- | --- |
| 400 | Validation error | Missing/empty site, session or slot identifier | Correct the scan request |
| 404 | `PARKING_SESSION_NOT_FOUND` | No active session in the operator's tenant/site | Refresh session list and scan again if still active |
| 409 | `NO_AVAILABLE_SLOT` | Preferred slot is no longer available | Refresh Space and select an available slot |
| 503 | `PARKING_SLOT_UNAVAILABLE` | FacilityService cannot safely claim the slot | Retry after the FacilityService recovers |

Repeated scans of an open session return its persisted location. If Operations fails to persist a Facility claim, the existing lease attempts to release the slot.

### Manual scan lookup

Operators without a camera can enter a plate from an available, unassigned slot. The lookup resolves an existing active session; it does not create a walk-in session or move one that already has a location. The client then submits the resolved session ID to the existing scan endpoint, which remains the only writer for slot assignment.

| Item | Contract |
| --- | --- |
| Method / URL | `GET /api/parking-sessions/active/lookup?siteId={siteId}&plate={plate}` |
| Authentication | Existing operator authentication and site identity resolution through `IOperatorIdentityClient` |
| Resource scope | Exactly one active session in the operator's tenant and requested site |
| Active session | `ACTIVE` or `PENDING_PAYMENT`, with no exit time |
| Manual-scan eligibility | The session has neither a recorded location timestamp nor a current slot |
| Plate matching | Normalized plate comparison |
| Image | Not accepted or changed by this lookup/scan flow |

#### Request sample

```http
GET /api/parking-sessions/active/lookup?siteId=693ee998-fb1c-413b-9130-27c983bf9327&plate=29A-12345
```

#### Response sample

```json
{
  "success": true,
  "data": {
    "sessionId": "f531d005-1904-43a0-b165-9344442a8b0d"
  }
}
```

| HTTP status | Machine code | Trigger |
| --- | --- | --- |
| 400 | Validation error | Missing site ID or invalid plate |
| 403 | `SITE_ACCESS_DENIED` | Operator cannot access the requested site |
| 404 | `PARKING_SESSION_NOT_FOUND` | No active session matches the normalized plate in this site |
| 409 | `AMBIGUOUS_ACTIVE_PARKING_SESSION` | More than one active session matches the plate |
| 409 | `PARKING_SESSION_ALREADY_LOCATED` | The matching session already has a current slot or location timestamp |

On successful lookup, the client calls `POST /api/parking-sessions/{sessionId}/scan?siteId={siteId}` with the selected `slotId`. If the session or slot changes between lookup and scan, the scan endpoint rechecks the authoritative state and may reject the write; clients must not report success unless the returned `currentSlotId` matches the selected slot.

## Simulated departure after checkout payment

PaymentService owns financial settlement. Operations binds the prepared checkout order to the parking session. When the payment success event matches that order and session scope, Operations records the settlement and automatically invokes the simulated gate departure. The departure uses the event timestamp as the exit time, completes the session, releases its local allocation, and requests Facility release for the scanned slot after the Operations commit. The simulated gate has no device integration. A booking deposit event does not match the session's bound checkout order.

### Deferred claim-scoped release

The Facility release endpoint identifies occupancy by site and slot ID. If Facility releases a slot, the response is lost, and another vehicle occupies it before a retry, the retry can release the newer occupancy. The same gap applies to scan compensation. Persisted departure prevents a repeat event from rewriting the original exit time, but cannot fence the Facility request. Claim-scoped release and recovery are deferred. The existing Facility API and schema are unchanged.

For an existing Operations database, verify that `parking_sessions` has `location_scanned_at`, `checkout_payment_order_id`, and `checkout_paid_at` before enabling the merged flow. The owning schema script declares these columns for newly provisioned databases. Existing databases require a separately reviewed schema transition.

## State outcomes

| Case | Observable contract |
| --- | --- |
| Before scan | Check-in session and image exist; any reservation allocation remains `RESERVED`; photo remains a pending UI assignment |
| Successful scan | `currentSlotId`, `locationScannedAt`, and occupied slot allocation are persisted; Facility physical state becomes `OCCUPIED` |
| Repeated scan | Returns existing active session assignment |
| Checkout complete | Gate departure sets the session to `COMPLETED`, releases its Operations allocation, and requests Facility release for a previously scanned slot |

