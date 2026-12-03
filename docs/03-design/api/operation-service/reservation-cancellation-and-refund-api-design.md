# Driver Reservation Cancellation Eligibility, REQUEST Saga & Independent Refund Tracking — API Design

| Metadata | Value |
| --- | --- |
| Status | DRAFT (Approved implementation plan for SPARK-336 / SPARK-356) |
| Contract version / date | v1.0 / 2026-12-02 |
| Owning service / author | OperationService & PaymentService / Nguyễn Tường Văn |
| Jira design / implementation / verification | `SPARK-336` (Story) / `SPARK-356` (BE) / `SPARK-357` (FE) / `SPARK-358` (QA) |
| Requirements baseline | SRS v1.1 (`04-reservations-allocation.md`), `UC-RES-03`, `UC-INC-02`, `FR-RES-08`, `FR-RES-09`, `FR-RES-12`, `FR-PAY-06` |
| Implementation | `feat/SPARK-336-reservation-cancellation-and-refund` |

## Overview

Đặc tả API cho phép Driver kiểm tra điều kiện được phép hủy đặt chỗ trước, gửi yêu cầu hủy bất đồng bộ theo mô hình Account-current `REQUEST` Saga, theo dõi kết quả hủy đặt chỗ tách biệt khỏi trạng thái phiên đỗ vật lý, và tra cứu trạng thái hoàn tiền độc lập thuộc quyền sở hữu của `PaymentService`.

| Traceability | Reference |
| --- | --- |
| Applicable FR / BR / UC / US | `FR-RES-08`, `FR-RES-09`, `FR-RES-12`, `FR-PAY-06`; `BR-RES-03`, `BR-RES-05`, `BR-RES-07`; `UC-RES-03`, `UC-INC-02`; `US-D10` |
| Permission / service ownership | Driver role (`own-account scope`) · `OperationService` (eligibility, cancellation lifecycle, claim release, abuse policy) · `PaymentService` (verified funds & refund execution/status) · `UserService` (`CANCEL_OWN_RESERVATION` / `reservation.cancel` current authority) |
| Approved decisions | [Authorization Freshness ADR](../../../02-architecture/architecture-decisions/authorization-freshness-and-current-access.md), [Operation Classification Matrix](../../../01-requirements/srs/authorization-operation-classification.md), [SPARK-273 Amendment](../../../05-project-management/decision-log/2026-11-18-SPARK-273-reservation-contract-amendment.md) |

> [!IMPORTANT]
> **Ranh giới Dữ liệu & Nghiệp vụ:**
> - `OperationService` sở hữu trạng thái đặt chỗ (`CANCELLED`), nhả claim chưa sử dụng (`ActiveClaimSlotId`, `SlotAllocationRow` trạng thái `RESERVED`), ghi nhận `ReservationCancellationEvidence` và tính `restricted_until` theo chính sách lạm dụng toàn cục.
> - `PaymentService` sở hữu toàn bộ việc đối soát tiền thực thu đã xác minh và thực thi/theo dõi hoàn tiền (`refund_requests` & `payment_transactions`). Hủy đặt chỗ không bao giờ giải phóng phiên đỗ vật lý (`PARKING`) đang chiếm chỗ và không tự bịa phí phạt còn thiếu hay % hoàn tiền mặc định ngoài điều khoản đã chấp nhận.

---

## API Specification

---

### Thao tác 1: Kiểm tra Điều kiện Hủy Đặt chỗ (Check Cancellation Eligibility)

| Item | Contract |
| --- | --- |
| Method / URL | `GET /api/me/reservations/{reservationId}/cancellation-eligibility` |
| Availability | Implemented on `feat/SPARK-336-reservation-cancellation-and-refund` (`OperationService`) |
| Authentication | Bearer JWT (RFC 6750) |
| Freshness / invocation origin | `TOKEN` (local JWT validation + own-account ownership enforcement; stale-claim window up to 15-minute access token lifetime accepted) |
| Permission / account state | Role `driver`, own-account resource scope (`ReservationRow.AccountId == CurrentActor.AccountId`); restricted accounts remain permitted to cancel existing reservations |
| Resource scope | Own reservation only |
| Content type | Response: `application/json` |
| Headers | `Authorization: Bearer <driver-jwt>` |

#### Request sample

No body.

| Field | Location | Type / format | Required / nullable | Constraints and meaning | Example |
| --- | --- | --- | --- | --- | --- |
| `reservationId` | path | UUID v4 | Required / Non-null | Định danh reservation thuộc tài khoản Driver đang đăng nhập | `9d4a9a74-1c2b-4f88-9e1d-1234567890ab` |

#### Response sample

HTTP 200 OK.

```json
{
  "success": true,
  "data": {
    "reservationId": "9d4a9a74-1c2b-4f88-9e1d-1234567890ab",
    "reservationStatus": "CONFIRMED",
    "eligible": true,
    "blockedReasonCode": null,
    "blockedReasonMessage": null,
    "effectiveMode": "VOLUNTARY",
    "facilityFailureEligible": false,
    "facilityFailureEarnedAt": null,
    "refundEligible": true,
    "refundCutoffAt": "2026-12-02T13:45:00+00:00",
    "refundTermsSummary": "Non-refundable deposit applies if cancelled within 15 minutes of reservation start time.",
    "isCurrentlyRestricted": false,
    "currentRestrictedUntil": null
  }
}
```

| Field | Type / format | Nullable / optional | Meaning | Example |
| --- | --- | --- | --- | --- |
| `reservationId` | UUID | Non-null | Mã đặt chỗ được đánh giá | `9d4a9a74-...` |
| `reservationStatus` | string | Non-null | Trạng thái hiện tại của đặt chỗ (`PENDING_PAYMENT`, `CONFIRMED`, `ALLOCATED`, `PARKING`, `COMPLETED`, `EXPIRED`, `NO_SHOW`, `CANCELLED`, `INVALIDATED`, `UNFULFILLABLE`) | `"CONFIRMED"` |
| `eligible` | boolean | Non-null | Có được phép gửi yêu cầu hủy lúc này hay không (`false` với `PARKING`, `COMPLETED`, `EXPIRED`, `NO_SHOW`, `CANCELLED`) | `true` |
| `blockedReasonCode` | string | Nullable | Mã lý do chặn nếu `eligible = false` (`CANNOT_CANCEL_PARKING`, `ALREADY_CANCELLED`, `BOOKING_COMPLETED`, `BOOKING_EXPIRED`, `NO_SHOW_RECORDED`, `RESERVATION_CLOSED`) | `null` |
| `blockedReasonMessage` | string | Nullable | Diễn giải lý do chặn cho Driver | `null` |
| `effectiveMode` | string | Nullable | Chế độ hủy áp dụng (`"FACILITY_FAILURE"` hoặc `"VOLUNTARY"`); `null` nếu không đủ điều kiện hủy | `"VOLUNTARY"` |
| `facilityFailureEligible` | boolean | Non-null | Đặt chỗ đã đạt quyền hoàn tiền do sự cố bãi (`F`) và chưa vào bãi thực tế | `false` |
| `facilityFailureEarnedAt` | ISO-8601 UTC | Nullable | Thời điểm đạt quyền `facility-failure` nếu có | `null` |
| `refundEligible` | boolean | Non-null | Có đủ điều kiện gửi yêu cầu hoàn tiền cho phần cọc đã thu xác minh hay không | `true` |
| `refundCutoffAt` | ISO-8601 UTC | Nullable | Mốc cutoff hoàn tiền tự nguyện (`expectedStartTime - 15 phút`) | `"2026-12-02T13:45:00+00:00"` |
| `refundTermsSummary` | string | Non-null | Tóm tắt điều khoản hoàn tiền đã chấp nhận khi đặt chỗ | `"Non-refundable deposit..."` |
| `isCurrentlyRestricted` | boolean | Non-null | Tài khoản hiện có đang bị hạn chế **tạo đặt chỗ mới** hay không (không chặn hủy booking hiện có) | `false` |
| `currentRestrictedUntil` | ISO-8601 UTC | Nullable | Mốc hết hạn hạn chế đặt chỗ mới nếu có | `null` |

#### Validation and error responses

| HTTP status | Machine code | Trigger | Response example / schema | Client recovery |
| --- | --- | --- | --- | --- |
| `401` | `UNAUTHENTICATED` | Thiếu hoặc token JWT không hợp lệ/hết hạn | `{"success":false,"code":"UNAUTHENTICATED","message":"Authentication is required.","errors":[]}` | Đăng nhập lại / refresh token |
| `403` | `FORBIDDEN` | Token không có vai trò `driver` | `{"success":false,"code":"FORBIDDEN","message":"Access is denied.","errors":[]}` | Dùng tài khoản Driver hợp lệ |
| `404` | `RESERVATION_NOT_FOUND` | `reservationId` không tồn tại hoặc thuộc tài khoản khác | `{"success":false,"code":"RESERVATION_NOT_FOUND","message":"Reservation was not found.","errors":[]}` | Kiểm tra lại ID đặt chỗ |

---

### Thao tác 2: Gửi Yêu cầu Hủy Đặt chỗ Bất đồng bộ (Admit Cancellation REQUEST)

| Item | Contract |
| --- | --- |
| Method / URL | `POST /api/me/reservations/{reservationId}/cancel-requests` |
| Availability | Implemented on `feat/SPARK-336-reservation-cancellation-and-refund` (`OperationService`) |
| Authentication | Bearer JWT (RFC 6750) |
| Freshness / invocation origin | **`REQUEST`** — Account-current asynchronous authorization via `ReservationCancellationMachine` (`UserService` `CANCEL_OWN_RESERVATION` / `reservation.cancel`) |
| Permission / account state | Role `driver`, own-account scope; UserService validates current User/Account/role authority asynchronously before finalization |
| Resource scope | Own future reservation (`PENDING_PAYMENT`, `CONFIRMED`, `ALLOCATED`) |
| Content type | Request: `application/json` (body optional) / Response: `application/json` |
| Headers | `Authorization: Bearer <driver-jwt>`, `Idempotency-Key: <UUID v4>` (bắt buộc) |

#### Request sample

```json
{
  "reasonMode": "VOLUNTARY"
}
```

| Field | Location | Type / format | Required / nullable | Constraints and meaning | Example |
| --- | --- | --- | --- | --- | --- |
| `reservationId` | path | UUID v4 | Required / Non-null | Định danh đặt chỗ cần hủy | `9d4a9a74-1c2b-4f88-9e1d-1234567890ab` |
| `Idempotency-Key` | header | UUID v4 | Required / Non-null | Khóa chống gửi lặp; gắn với `(accountId, reservationId, idempotencyKey)` | `7f4c9001-22a1-4c9b-9f11-8899aabbccdd` |
| `reasonMode` | body | string | Optional / Nullable | `null` (server tự suy luận `FACILITY_FAILURE` nếu đang có quyền hoặc `VOLUNTARY`), `"VOLUNTARY"`, hoặc `"FACILITY_FAILURE"` | `"VOLUNTARY"` |

*(Unknown JSON properties ignored per ASP.NET Core default binding; missing/empty body defaults `reasonMode` to `null`.)*

#### Response sample

HTTP `202 Accepted`, Header `Location: /api/cancellation-requests/{cancellationRequestId}`.

```json
{
  "success": true,
  "data": {
    "cancellationRequestId": "5a8a7712-33b4-4e11-8a9d-001122334455",
    "reservationId": "9d4a9a74-1c2b-4f88-9e1d-1234567890ab",
    "state": "CHECKING",
    "outcomeCode": null,
    "pollAfterSeconds": 3
  }
}
```

| Field | Type / format | Nullable / optional | Meaning | Example |
| --- | --- | --- | --- | --- |
| `cancellationRequestId` | UUID | Non-null | Mã biên nhận bền vững của yêu cầu hủy (`REQUEST` Saga correlation ID) | `5a8a7712-...` |
| `reservationId` | UUID | Non-null | Mã đặt chỗ mục tiêu | `9d4a9a74-...` |
| `state` | string | Non-null | Trạng thái biên nhận hủy (`CHECKING`, `FINALIZING`, `CANCELLED`, `REJECTED`, `DENIED`, `FAILED_DEPENDENCY`) | `"CHECKING"` |
| `outcomeCode` | string | Nullable | Mã kết quả nếu kết thúc từ chối/lỗi phụ thuộc | `null` |
| `pollAfterSeconds` | integer | Non-null | Gợi ý khoảng thời gian client kiểm tra lại hoặc dùng SignalR `ReservationProgressHub` | `3` |

#### Validation and error responses

| HTTP status | Machine code | Trigger | Response example / schema | Client recovery |
| --- | --- | --- | --- | --- |
| `400` | `INVALID_REQUEST` | Thiếu/sai định dạng `Idempotency-Key` UUID hoặc `reasonMode` không hợp lệ | `{"success":false,"code":"INVALID_REQUEST","message":"Request validation failed.","errors":[...]}` | Sinh `Idempotency-Key` UUID hợp lệ và gửi lại |
| `401` | `UNAUTHENTICATED` | Thiếu/sai JWT | Standard `ApiErrors` | Đăng nhập lại |
| `403` | `FORBIDDEN` | Không phải vai trò `driver` | Standard `ApiErrors` | Dùng tài khoản Driver |
| `404` | `RESERVATION_NOT_FOUND` | Đặt chỗ không tồn tại hoặc thuộc tài khoản khác | Standard `ApiErrors` | Không tiết lộ tài nguyên của account khác |
| `409` | `IDEMPOTENCY_KEY_REUSED` | Tái sử dụng `Idempotency-Key` với `reasonMode` khác | Standard `ApiErrors` | Dùng UUID mới cho yêu cầu khác |
| `409` | `CANNOT_CANCEL_PARKING` | Đặt chỗ đang ở trạng thái `PARKING` (xe đã vào bãi) | Standard `ApiErrors` | Không thể hủy lượt đang đỗ; dùng luồng checkout |
| `409` | `FACILITY_FAILURE_NOT_ELIGIBLE` | Client chọn `FACILITY_FAILURE` nhưng đặt chỗ chưa đạt quyền `facility-failure` | Standard `ApiErrors` | Gửi lại với `VOLUNTARY` hoặc bỏ trống `reasonMode` |
| `503` | `RESERVATION_ADMISSION_DISABLED` | Saga hủy/đặt chỗ chưa bật cấu hình runtime | Standard `ApiErrors` | Thử lại sau |

---

### Thao tác 3: Tra cứu Trạng thái Yêu cầu Hủy (Read Cancellation Request Status)

| Item | Contract |
| --- | --- |
| Method / URL | `GET /api/cancellation-requests/{requestId}` |
| Availability | Implemented on `feat/SPARK-336-reservation-cancellation-and-refund` (`OperationService`) |
| Authentication | Bearer JWT (RFC 6750) |
| Freshness / invocation origin | `TOKEN` (own-account query read) |
| Permission / account state | Role `driver`, own-account scope (`ReservationCancellationRequest.AccountId == CurrentActor.AccountId`) |
| Resource scope | Own cancellation request only |
| Content type | Response: `application/json` |
| Headers | `Authorization: Bearer <driver-jwt>` |

#### Request sample

No body. `requestId` (path, UUID v4, required).

#### Response sample

HTTP 200 OK.

```json
{
  "success": true,
  "data": {
    "cancellationRequestId": "5a8a7712-33b4-4e11-8a9d-001122334455",
    "reservationId": "9d4a9a74-1c2b-4f88-9e1d-1234567890ab",
    "requestedMode": "VOLUNTARY",
    "state": "CANCELLED",
    "accountCheck": "SUCCEEDED",
    "outcomeCode": null,
    "resolvedReason": "VOLUNTARY",
    "refundRequested": true,
    "restrictedUntil": null,
    "admittedAt": "2026-12-02T10:00:00+00:00",
    "decidedAt": "2026-12-02T10:00:00.250000+00:00",
    "completedAt": "2026-12-02T10:00:00.400000+00:00",
    "progressVersion": 3
  }
}
```

---

### Thao tác 4: Đọc Chi tiết Đặt chỗ (Backward-compatible Extension of `GET /api/me/reservations/{id}`)

| Item | Contract |
| --- | --- |
| Method / URL | `GET /api/me/reservations/{id}` |
| Availability | Extended on `feat/SPARK-336-reservation-cancellation-and-refund` (`OperationService`) |
| Authentication / Freshness | Bearer JWT / `TOKEN` (own-account scope) |

Giữ nguyên 100% các trường hiện có của `BookingView` (`reservationId`, `state`, `siteId`, `requestedSlotId`, `start`, `end`, `holdExpiresAt`, `orderId`, `bookedAmount`, `depositAmount`, `currency`, `confirmedAt`, `createdAt`, `zeroReceiptId`, `requestId`, `vehicle`, `siteName`, `siteAddress`, `licensePlate`, `allocatedSlotId`, `allocationStatus`, `parkingSessionId`, `paymentStatus`) và bổ sung các trường nullable/read-only sau:

| Field | Type / format | Nullable / optional | Meaning |
| --- | --- | --- | --- |
| `cancelledAt` | ISO-8601 UTC | Nullable | Thời điểm đặt chỗ chuyển sang `CANCELLED` |
| `cancellationReason` | string | Nullable | `"VOLUNTARY"`, `"FACILITY_FAILURE"`, hoặc `"ADMIN_CORRECTION"` |
| `facilityFailureEligible` | boolean | Non-null | Có đang giữ quyền `facility-failure` hợp lệ chưa sử dụng hay không |
| `facilityFailureEarnedAt` | ISO-8601 UTC | Nullable | Thời điểm đạt quyền `facility-failure` |
| `physicalSessionState` | string | Nullable | Trạng thái phiên đỗ vật lý liên kết (`ACTIVE`, `PENDING_PAYMENT`, `COMPLETED`, ...) — tách biệt khỏi trạng thái hủy & hoàn tiền |

---

### Thao tác 5: Tra cứu Trạng thái Hoàn tiền Độc lập (Read Independent Refund Status)

| Item | Contract |
| --- | --- |
| Method / URL | `GET /api/v1/payments/reservations/{reservationId}/refund-status` |
| Availability | Implemented on `feat/SPARK-336-reservation-cancellation-and-refund` (`PaymentService`) |
| Authentication | Bearer JWT (RFC 6750) |
| Freshness / invocation origin | `TOKEN` (own-account query read in authoritative `PaymentService`) |
| Permission / account state | Role `DRIVER` / `driver`, own-account scope (`PaymentOrder.AccountId == CurrentActor.AccountId`) |
| Resource scope | Own reservation payment order only |
| Content type | Response: `application/json` |
| Headers | `Authorization: Bearer <driver-jwt>` |

#### Request sample

No body. `reservationId` (path, UUID v4, required).

#### Response sample

HTTP 200 OK.

```json
{
  "success": true,
  "data": {
    "reservationId": "9d4a9a74-1c2b-4f88-9e1d-1234567890ab",
    "paymentOrderId": "2e6a1100-9c88-4a22-9100-abcdef123456",
    "refundOutcome": "REFUND_PENDING",
    "verifiedCollectedAmount": 50000,
    "refundRequestId": "8c112233-4455-4667-8899-aabbccddeeff",
    "refundAmount": 50000,
    "currency": "VND",
    "reason": "VOLUNTARY_CANCELLATION",
    "updatedAt": "2026-12-02T10:00:01+00:00",
    "reconciliationNote": null
  }
}
```

| Field | Type / format | Nullable / optional | Meaning |
| --- | --- | --- | --- |
| `reservationId` | UUID | Non-null | Mã đặt chỗ |
| `paymentOrderId` | UUID | Non-null | Mã đơn thanh toán gắn với đặt chỗ |
| `refundOutcome` | string | Non-null | Trạng thái hoàn tiền tách biệt: `NONE`, `REFUND_PENDING`, `UNKNOWN`, `COMPLETED`, `FAILED` |
| `verifiedCollectedAmount` | decimal | Non-null | Tổng tiền **thực thu đã xác minh** (`PaymentTransaction` `PAYMENT` + `SUCCESS`) |
| `refundRequestId` | UUID | Nullable | Mã yêu cầu hoàn tiền (`refund_requests.id`) nếu có |
| `refundAmount` | decimal | Nullable | Số tiền hoàn được ghi nhận |
| `currency` | string | Non-null | Mã tiền tệ (`VND`) |
| `reason` | string | Nullable | Lý do yêu cầu hoàn tiền từ Operations/Payment |
| `updatedAt` | ISO-8601 UTC | Nullable | Thời điểm cập nhật gần nhất |
| `reconciliationNote` | string | Nullable | Ghi chú đối soát khi `refundOutcome == "UNKNOWN"` (tuyệt đối không tự resolve ngầm) |

#### Validation and error responses (`PaymentService`)

| HTTP status | Machine code | Trigger | Response example / schema | Client recovery |
| --- | --- | --- | --- | --- |
| `401` | `UNAUTHORIZED` | Thiếu hoặc JWT không hợp lệ | `PaymentService` error envelope | Đăng nhập lại |
| `403` | `FORBIDDEN` | Token không có `account_id` hoặc không phải role `driver` | `PaymentService` error envelope | Dùng đúng tài khoản Driver |
| `404` | `ORDER_NOT_FOUND` | Không tìm thấy đơn thanh toán thuộc tài khoản cho `reservationId` | `PaymentService` error envelope | Không làm lộ đơn của tài khoản khác |

---

### Authorization workflow (`REQUEST` §5 Mandatory Checklist)

1. **Exact user/API vs device/service paths:** User API: `POST /api/me/reservations/{reservationId}/cancel-requests` (`REQUEST`). Read status: `GET /api/cancellation-requests/{requestId}` (`TOKEN`) and `GET /api/v1/payments/reservations/{reservationId}/refund-status` (`TOKEN`). Expiry/no-show scheduler paths remain separate `SERVICE` commands.
2. **Trusted actor snapshot & authorization fields:** `UserId`, `AccountId`, `Role = "driver"` extracted from locally validated JWT (`ICurrentActor`). **Zero raw JWT/refresh tokens persisted.**
3. **Authoritative UserService policy & outcome:** Sends `AccountAccessRequestV1` with `Operation = "CANCEL_OWN_RESERVATION"`; `UserService` checks current User/Account/role/permission `"reservation.cancel"` and replies `AccountAccessDecisionV1` (`ALLOWED` / `CURRENT_ACCESS_DENIED`).
4. **Pending response & client observation:** Returns `202 Accepted` + `CancellationReceipt` (`state = "CHECKING"`) + `Location: /api/cancellation-requests/{requestId}`; client observes via `GET /api/cancellation-requests/{requestId}` or SignalR `ReservationProgressHub.SubscribeCancellation(requestId)`.
5. **Authorization gate:** Before a timely valid `Allowed` matching `(WorkflowId, AttemptId, AttemptNumber=1, UserId, AccountId, Role="driver", Operation="CANCEL_OWN_RESERVATION")`, **NO cancellation, NO claim release, NO restriction counter increment, and NO refund disposition** may occur.
6. **Speculative work before `Allowed`:** **None** (strictly read-only eligibility pre-check at admission). Denial (`DENIED`) or timeout (`FAILED_DEPENDENCY`) leaves the reservation usable with zero side effects.
7. **Combined branch join:** Single authorization branch + durable `FINALIZING` local guarded transaction.
8. **Saga correlation, states, timeouts, bounded retry:** `ReservationCancellationMachine` correlates by `ReservationCancellationRequest.Id` (`CHECKING → FINALIZING → CANCELLED | REJECTED | DENIED | FAILED_DEPENDENCY`). Quartz `ReservationDeadlineJob` enforces `OverallDeadline` (`ReservationAdmission:OverallTimeoutSeconds`). MassTransit configured with bounded intervals (`1s, 5s, 15s` / `250ms`).
9. **Idempotency & unknown reconciliation:** `(account_id, reservation_id, idempotency_key)` unique constraint + advisory lock `LockAdmissionAsync` + SHA-256 intent fingerprint (`409 IDEMPOTENCY_KEY_REUSED` on mismatch). `PaymentTransaction.Status == UNKNOWN` stays `"UNKNOWN"` until external reconciliation.
10. **Resource ownership & business invariants:** `ReservationRow.AccountId == CurrentActor.AccountId`. `PARKING` or active `ParkingSessionRow` blocks cancellation (`CANNOT_CANCEL_PARKING`). Claims released once; `ReservationCancellationEvidence` `UNIQUE(reservation_id)` guarantees single voluntary abuse count.
11. **Post-ALLOW revocation race:** If Account access changes after `Allowed` is accepted, finalization proceeds on the admitted decision; concurrent `CheckIn` (`PARKING`), `Payment`, `ExpireHold`, or `NoShow` is serialized via `LockAccountAsync → LockSiteAsync → LockVehicleAsync` (**one wins**).
12. **Pivot, compensation & forward recovery:** Durable local commit (`CANCELLED` + `ReservationCancellationEvidence` + EF Transactional Outbox `RequestReservationDispositionV1` / `ReservationHoldChangedV1`) is atomic; outbox guarantees forward delivery to `PaymentService` without rollback of the committed cancellation.
13. **Manual review & observability:** `UNKNOWN` money retains `reconciliationNote`; structured logs emit correlation/request IDs without PII/tokens.

---

### Retry and state outcomes

| Case | Observable contract |
| --- | --- |
| Repeated `POST .../cancel-requests` with same `Idempotency-Key` and same `reasonMode` | Returns `202 Accepted` with the existing `CancellationReceipt` (current state). |
| Repeated `POST .../cancel-requests` with same `Idempotency-Key` and different `reasonMode` | Returns `409 Conflict` (`IDEMPOTENCY_KEY_REUSED`). |
| Concurrent `Cancel` vs `CheckIn` (`PARKING`) | Serialized via `LockAccount → LockSite → LockVehicle`; if `CheckIn` commits first, cancellation finishes as `REJECTED` (`CANNOT_CANCEL_PARKING`) and physical session remains untouched. |
| `UserService` denies or times out | Receipt becomes `DENIED` / `FAILED_DEPENDENCY`; reservation remains usable. |
| `PaymentService` has `UNKNOWN` payment/refund transaction | `GET .../refund-status` returns `refundOutcome = "UNKNOWN"` with `reconciliationNote`; never silently promoted to `COMPLETED` or `NONE`. |

---

## Sequence Diagram

```mermaid
sequenceDiagram
    actor Driver
    participant OpAPI as OperationService API
    participant OpDB as OperationDb + Outbox
    participant Saga as ReservationCancellationMachine
    participant UserSvc as UserService
    participant PaySvc as PaymentService

    Driver->>OpAPI: GET /api/me/reservations/{id}/cancellation-eligibility
    OpAPI-->>Driver: 200 OK (Eligibility + Refund Terms)
    Driver->>OpAPI: POST /api/me/reservations/{id}/cancel-requests (Idempotency-Key)
    OpAPI->>OpDB: Persist CHECKING receipt + Start outbox
    OpAPI-->>Driver: 202 Accepted (Location: /api/cancellation-requests/{requestId})
    Saga->>UserSvc: AccountAccessRequestV1 (CANCEL_OWN_RESERVATION)
    UserSvc-->>Saga: AccountAccessDecisionV1 (Allowed / Denied)
    alt Allowed
        Saga->>OpDB: LockAccount -> LockSite -> LockVehicle -> Cancel + Evidence + Outbox Disposition
        OpDB-->>PaySvc: RequestReservationDispositionV1 (async)
        PaySvc->>PaySvc: Idempotent create RefundRequest (REFUND_REQUESTED)
    else Denied / Timeout
        Saga->>OpDB: Mark DENIED / FAILED_DEPENDENCY (booking stays usable)
    end
    Driver->>OpAPI: GET /api/cancellation-requests/{requestId}
    OpAPI-->>Driver: 200 OK (CANCELLED / REJECTED / DENIED)
    Driver->>PaySvc: GET /api/v1/payments/reservations/{id}/refund-status
    PaySvc-->>Driver: 200 OK (REFUND_PENDING / UNKNOWN / COMPLETED / FAILED / NONE)
```

---

## Open questions and deferred items

| Item | Decision or implementation gap | Affected operation | Owner / Jira | Approval reference |
| --- | --- | --- | --- | --- |
| `OPEN-PAY-01` | Automated PayOS payout execution (actual bank transfer) is outside MVP; `PaymentService` records `RefundRequest` (`REFUND_REQUESTED`) for reconciliation/settlement. | `GET .../refund-status` | PaymentService / `SPARK-247` | SRS `05-sessions-operations.md` |

## Review checks

- [x] Jira acceptance criteria (`SPARK-336` / `SPARK-356`) covered.
- [x] Requirements and ownership linked (`OperationService` vs `PaymentService` vs `UserService`).
- [x] Routes, fields, nullability, examples and errors consistent.
- [x] `REQUEST` §5 mandatory checklist fully documented.
- [x] `TOKEN` stale window and `UNKNOWN` financial handling explicit.
