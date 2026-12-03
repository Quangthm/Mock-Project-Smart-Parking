# Driver Reservation Cancellation & Refund Tracking — API Contract Specification

> **Feature Key:** `SPARK-336` (`US-D10`) · Subtasks: `SPARK-356` (BE), `SPARK-357` (FE), `SPARK-358` (QA)  
> **Service Owners:** `OperationService` (Cancellation Eligibility, `REQUEST` Saga, Claim Release, Abuse Policy) & `PaymentService` (Verified Collected Funds & Refund Outcome)  
> **Target Routes:**
> - `GET /api/me/reservations/{reservationId}/cancellation-eligibility` (`OperationService`, `TOKEN`)
> - `POST /api/me/reservations/{reservationId}/cancel-requests` (`OperationService`, `REQUEST` → `202 Accepted`)
> - `GET /api/cancellation-requests/{requestId}` (`OperationService`, `TOKEN`)
> - `GET /api/me/reservations/{id}` (`OperationService`, `TOKEN`, backward-compatible extension)
> - `GET /api/v1/payments/reservations/{reservationId}/refund-status` (`PaymentService`, `TOKEN`)
> **Detailed Design:** [reservation-cancellation-and-refund-api-design.md](../../../03-design/api/operation-service/reservation-cancellation-and-refund-api-design.md)  
> **Document Revision:** `v1.0`  
> **Contract Status:** `Draft` (`feat/SPARK-336-reservation-cancellation-and-refund`)

---

## 1. Endpoints Summary

| Service | Method | Route | Freshness | Auth / Scope | Success Status |
| :--- | :---: | :--- | :---: | :--- | :---: |
| `OperationService` | `GET` | `/api/me/reservations/{reservationId:guid}/cancellation-eligibility` | `TOKEN` | `driver`, own-account | `200 OK` |
| `OperationService` | `POST` | `/api/me/reservations/{reservationId:guid}/cancel-requests` | `REQUEST` | `driver`, own-account + `Idempotency-Key` | `202 Accepted` |
| `OperationService` | `GET` | `/api/cancellation-requests/{requestId:guid}` | `TOKEN` | `driver`, own-account | `200 OK` |
| `OperationService` | `GET` | `/api/me/reservations/{id:guid}` | `TOKEN` | `driver`, own-account | `200 OK` |
| `PaymentService` | `GET` | `/api/v1/payments/reservations/{reservationId:guid}/refund-status` | `TOKEN` | `DRIVER,driver`, own-account | `200 OK` |

## 2. Core Invariants

1. **No speculative cancel/release/refund before `Allowed`:** `POST .../cancel-requests` only persists a durable `CHECKING` receipt (`reservation_cancellation_requests`) and starts `ReservationCancellationMachine` sending `AccountAccessRequestV1(Operation="CANCEL_OWN_RESERVATION")`. `DENIED` or `FAILED_DEPENDENCY` leaves the reservation usable.
2. **PARKING cannot be cancelled:** Bookings in `PARKING` or with an open physical `ParkingSessionRow` fail with `CANNOT_CANCEL_PARKING` (`409` at admission or `REJECTED` at guarded finalization).
3. **Single release & single voluntary count:** Guarded serialization (`LockAccountAsync → LockSiteAsync → LockVehicleAsync`) ensures claims are released once and `ReservationCancellationEvidence` (`UNIQUE(reservation_id)`) counts accepted `VOLUNTARY` cancellations once under SRS §04 rapid (`2` in `15m` → `3h`) and daily (`5`/day `Asia/Ho_Chi_Minh` → next midnight) rules. `FACILITY_FAILURE` and `EXPIRED` are excluded; restricted users can still cancel existing bookings.
4. **Separated refund execution & `UNKNOWN` honesty:** `OperationService` sends `RequestReservationDispositionV1` via transactional outbox only for verified collected funds meeting accepted terms (`FACILITY_FAILURE` or `VOLUNTARY` strictly before `expectedStartTime - 15m`, plus zero-deposit disposition via `UnitOfWork`). `PaymentService` exposes `refundOutcome` ∈ `{NONE, REFUND_PENDING, UNKNOWN, COMPLETED, FAILED}`; `UNKNOWN` is never silently resolved.
