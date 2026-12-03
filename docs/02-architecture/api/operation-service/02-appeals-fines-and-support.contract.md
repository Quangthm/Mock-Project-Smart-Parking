# Driver Support, Financial Appeals, Session Fines & Facility-Failure Visibility — API Contract Specification

> **Feature Key:** `SPARK-335` (`SPARK-353`, `SPARK-354`, `SPARK-355`)  
> **Acceptance Criteria:** `AC-129` – `AC-139` (`docs/04-testing/requirements-traceability/acceptance-scenarios.md`)  
> **Service Owners:**
> - **Operation Service (`SmartParking.OperationService`)**: Reservation `FACILITY_FAILURE` reason projection, `SessionFine`, durable `SessionCheckoutPreparation` cutoff, and `FinancialAppeal` (`SUBMITTED -> IN_REVIEW -> ACCEPTED / REJECTED`)
> - **Payment & Pricing Service (`SmartParking.PaymentService`)**: Covered-visit + fine checkout calculation, authorized eligible `RefundRequest` (`REFUND_REQUESTED -> REFUND_APPROVED -> REFUND_SUBMITTED -> REFUND_COMPLETED / REJECTED`), and refundable balance enforcement (`BR-REF-01`)
> - **Notification & Audit Service (`SmartParking.NotificationAuditService`)**: General Support Tickets (`OPEN -> IN_PROGRESS -> WAITING_FOR_CUSTOMER -> RESOLVED -> CLOSED`) without refund authority, plus status notifications
> **Document Revision:** `v1.0`  
> **Contract Status:** `Approved`

---

## 1. Architectural Guardrails & Service Ownership

1. **Zero Cross-DB Queries:** No service queries another service's database directly. Cross-service interactions occur via scoped HTTP endpoints (S2S JWT or forwarded authenticated user bearer token) or RabbitMQ integration events (`MassTransit`).
2. **FacilityService Isolation:** `FacilityService`'s `/api/operator/sites/{siteId}/tickets` (`OperatorOperationsController`) remains strictly Operator-scoped and untouched. Drivers must never access it.
3. **Separate Lifecycles (`C09`):**
   - **Operations Decision** (`Appeal.Status`: `SUBMITTED | IN_REVIEW | ACCEPTED | REJECTED`) is owned solely by `OperationService`.
   - **Payment Refund Outcome** (`RefundRequest.Status`: `NOT_APPLICABLE | REFUND_REQUESTED | REFUND_APPROVED | REFUND_SUBMITTED | REFUND_COMPLETED | REJECTED`) is owned solely by `PaymentService`. Accepting an appeal does **not** claim money has been refunded.
4. **Checkout Cutoff & Fine Authority (`C01`–`C10`):**
   - Submitting or leaving an appeal `SUBMITTED` or `IN_REVIEW` does **not** pause or block normal checkout and departure (`AC-131`).
   - `OperationService` persists a durable `SessionCheckoutPreparation` cutoff snapshot **before** calling `PaymentService` `/api/v1/payments/orders/prepare` (`AC-132`).
   - Post-cutoff acceptance preserves frozen payment order amounts (`AC-133`), never mutating an active order.
   - Speculative refunds on `PENDING`, `UNKNOWN`, or `FAILED` collections are strictly forbidden (`AC-134`, `AC-135`).
   - Monthly/yearly parking pass coverage waives ordinary parking fees only; issued non-waived fines remain payable at checkout (`AC-137`).
5. **Facility Failure Visibility (`AC-139`):**
   - `BookingView` (`GET /api/me/reservations`, `GET /api/me/reservations/{id}`) exposes nullable `cancellationReason` and `cancelledAt` from `reservation_cancellation_evidence` exclusively to the owning Driver (`AccountId`). Ticket or appeal submission for `FACILITY_FAILURE` explanations is blocked in Appeals and unnecessary for Drivers (`AC-130`, `AC-139`).

---

## 2. OperationService API Endpoints

### 2.1 Driver Reservation Detail Extension
- `GET /api/me/reservations` and `GET /api/me/reservations/{id:guid}` (`[Authorize(Roles = "driver")]`)
- Additive fields on `BookingView`:
  - `cancellationReason`: `string?` (`"VOLUNTARY" | "FACILITY_FAILURE" | "ADMIN_CORRECTION" | null`)
  - `cancelledAt`: `DateTimeOffset?`

### 2.2 Driver Financial Appeals (`/api/v1/me/appeals`, `[Authorize(Roles = "driver")]`)
- `GET /api/v1/me/appeals/eligible-targets`
  - Returns Driver-owned eligible appeal targets (`PAID_PARKING_FEE`, `PAID_CHECKOUT_FINE`, `ISSUED_UNPAID_FINE`) alongside existing appeal references (if already submitted). Excludes general unpaid parking fees, sessions with zero fines, hypothetical fines, and `FACILITY_FAILURE` cancellations.
- `GET /api/v1/me/appeals`
  - Lists Driver's own appeals with separate `status` (Operations) and `refundStatus` (Payment) projections.
- `GET /api/v1/me/appeals/{appealId:guid}`
  - Returns full appeal detail + audit timeline (`history`) for the owning Driver only (`404`/`403` for any other Driver).
- `POST /api/v1/me/appeals` (header: `Idempotency-Key` recommended/enforced when supplied)
  - Request:
    ```json
    {
      "targetType": "PAID_PARKING_FEE | PAID_CHECKOUT_FINE | ISSUED_UNPAID_FINE",
      "targetId": "uuid",
      "sessionFineId": "uuid | null",
      "reason": "string (10..2000)",
      "evidenceUrl": "string? (http/https or null)",
      "requestedAdjustmentAmount": 20000
    }
    ```
  - Responses:
    - `201 Created` (or `200 OK` with header `Idempotency-Replayed: true` on matching idempotent replay)
    - `400 / 422`: Validation failure or `APPEAL_TARGET_INELIGIBLE` / `FACILITY_FAILURE_APPEAL_NOT_ALLOWED`
    - `403 Forbidden`: `FORBIDDEN_TARGET_ACCESS`
    - `409 Conflict`: `DUPLICATE_APPEAL` (active/decided appeal already exists for target) or `IDEMPOTENCY_PAYLOAD_MISMATCH`

### 2.3 Operator / Owner Fines & Appeals (`/api/v1/sites/{siteId:guid}/...`)
- Auth: Authenticated `operator` (verified assigned to `siteId` via `ISiteAppealAuthorizer`; appeal review also verifies `APPEAL_REVIEW` permission) or `owner` (verified site tenant ownership via `ISiteOwnershipValidator`).
- `POST /api/v1/sites/{siteId:guid}/sessions/{sessionId:guid}/fines`
  - Issues an authoritative fine (`SessionFine`) on an open session (`ISSUED`).
- `GET /api/v1/sites/{siteId:guid}/sessions/{sessionId:guid}/fines`
  - Lists authoritative fines (`SessionFine`) issued for the session.
- `GET /api/v1/sites/{siteId:guid}/appeals`
  - Lists site appeals for Operator/Owner review.
- `POST /api/v1/sites/{siteId:guid}/appeals/{appealId:guid}/review`
  - Transitions `SUBMITTED -> IN_REVIEW`.
- `POST /api/v1/sites/{siteId:guid}/appeals/{appealId:guid}/escalate`
  - Marks `escalatedToOwner = true` while in `SUBMITTED` or `IN_REVIEW`.
- `POST /api/v1/sites/{siteId:guid}/appeals/{appealId:guid}/decide`
  - Request: `{ "decision": "ACCEPTED | REJECTED", "approvedAdjustmentAmount": 20000, "decisionNote": "..." }`
  - `ACCEPTED` executes cutoff-aware resolution (`PRE_CUTOFF_WAIVER`, `POST_CUTOFF_ADJUSTMENT`, or `SETTLED_REFUND_REQUESTED`).

---

## 3. PaymentService API Endpoints

### 3.1 Internal S2S Endpoints (`[Authorize(Policy = OperationsServiceAuthentication.AppealRefundsPolicy)]` or configured service key)
- `POST /internal/appeal-refunds`
  - Validates settled `PaymentTransaction` (`PaymentStatus.SUCCESS`), computes remaining refundable balance `verifiedPaidNetAmount - sum(nonRejectedRefundRequests)`, persists `RefundRequest` (`REFUND_REQUESTED`) idempotently by `idempotencyKey`, and publishes `RefundStatusChangedV1`.
  - Rejects `PENDING` / `UNKNOWN` / `FAILED` collections (`409 TRANSACTION_NOT_SETTLED`) and cap breaches (`422 REFUND_BALANCE_EXCEEDED`).
- `GET /internal/payments/accounts/{accountId:guid}/eligible-settled-orders`
  - Returns Driver's settled parking fee orders and paid penalty totals for Operations appeal target discovery.

### 3.2 Driver & Staff Refund Endpoints (`/api/v1/me/refunds`, `/api/v1/refunds`)
- `GET /api/v1/me/refunds/{refundId:guid}` & `GET /api/v1/me/refunds?orderId=...`: Owning Driver read of `RefundRequest` status.
- `POST /api/v1/refunds/{refundId:guid}/transition`: Authorized Operator/Owner progression (`REFUND_APPROVED`, `REFUND_SUBMITTED`, `REFUND_COMPLETED`, `REJECTED`) with audit actor & `RefundStatusChangedV1`.

---

## 4. NotificationAuditService API Endpoints (General Support)

### 4.1 Driver Support Endpoints (`[Authorize(Roles = "DRIVER,driver")]`, `/api/v1/support-tickets`)
- `GET /api/v1/support-tickets`: Lists Driver's own support tickets.
- `GET /api/v1/support-tickets/{id:guid}`: Returns ticket + messages for requester only (staff internal notes omitted).
- `POST /api/v1/support-tickets`: Creates async case (`OPEN`), no financial reference required, `Idempotency-Key` supported, grants zero refund authority (`AC-138`).
- `POST /api/v1/support-tickets/{id:guid}/messages`: Driver adds follow-up reply.

### 4.2 Staff Support Endpoints (`[Authorize(Policy = "SupportStaff")]`, `/api/v1/staff/support-tickets`)
- `GET /api/v1/staff/support-tickets`: Lists support tickets scoped to the caller's staff authority (`Admin`/`PLATFORM_ADMIN`: platform-wide; `Owner`: caller's owned tenants; `Operator`: caller's assigned sites) (filterable by `status`, `category`, `siteId`).
- `GET /api/v1/staff/support-tickets/{id:guid}`: Returns detailed ticket + messages within the caller's authorized staff scope.
- `PATCH /api/v1/staff/support-tickets/{id:guid}/status`: Transitions `OPEN -> IN_PROGRESS -> WAITING_FOR_CUSTOMER -> RESOLVED -> CLOSED` (invalid transitions return `409 Conflict`).
- `POST /api/v1/staff/support-tickets/{id:guid}/messages`: Staff reply message + in-app notification (`409 TICKET_CLOSED` if already closed).

### 4.3 Driver Parking Issue Reports (`NotificationAuditService`)
- Storage: `reported_issues` is owned by Notification & Audit; it is separate from threaded general-support tickets and Operations-owned site incidents.
- `POST /api/v1/reported-issues` (`[Authorize(Roles = "DRIVER,driver,CUSTOMER")]`)
  - Request: `{ "siteId": "uuid", "reporterName": "string", "reporterPhone": "string", "issueType": "LOST_VEHICLE_CARD | COMPLAINT | OTHER", "description": "string" }`.
  - Creates an `OPEN` report; the Driver identity is taken from the authenticated account, not the request body.
- `GET /api/v1/reported-issues`: Lists only the caller's reports that have not been hidden by that Driver.
- `DELETE /api/v1/reported-issues/{id:guid}`: Soft-deletes from the Driver's history. The Operator/audit record remains available.
- `GET /api/v1/staff/reported-issues?siteId={siteId:guid}` (`[Authorize(Policy = "SupportStaff")]`): Lists reports for the requested site only; Operators must have that site assigned. Platform Admin may inspect any site.
- `PATCH /api/v1/staff/reported-issues/{id:guid}/resolve?siteId={siteId:guid}`: Resolves an open report in the authorized site and records `resolvedById`, an identity-verified `resolvedByName` snapshot, and `resolvedAt`. A second resolution returns `409 ISSUE_ALREADY_RESOLVED`; an unavailable staff identity lookup returns `503 STAFF_IDENTITY_UNAVAILABLE`.
- Responses use the Notification & Audit `{ "success": true, "data": ... }` envelope. Report names and phone numbers are visible to the Driver who created the report and authorized site staff.
