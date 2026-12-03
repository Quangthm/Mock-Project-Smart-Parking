# Operator Incidents, Violation Review, Slot Overrides & Conflict Recovery — API Contract Specification (Operation Service)

> **Feature Key:** `SPARK-334` (`US-O05`) · Subtasks: `SPARK-350` (BE), `SPARK-351` (FE), `SPARK-352` (QA)  
> **Service Owner:** `Operation Service` (`SmartParking.OperationService`)  
> **Target Interface / Route:** `/api/v1/sites/{siteId}/incidents/...`, `/api/v1/sites/{siteId}/violations/...`, `/api/v1/sites/{siteId}/slot-overrides`, `/api/v1/sites/{siteId}/reservation-conflicts`, `/api/v1/sites/{siteId}/reservations/{reservationId}/conflict-recovery`  
> **Document Revision:** `v1.0`  
> **API Version:** `v1`  
> **Contract Status:** `Approved` (Implementation in progress on `feat/SPARK-334-incident-and-conflict-resolution`)  
> **Communication Type:** `Client-to-Backend HTTP REST`  
> **Author:** `Nguyễn Tường Văn`  
> **SRS / BR Baseline:** `SRS v1.1 (05-sessions-operations.md, 04-reservations-allocation.md)`, `BR-VIOL-02`, `BR-VIOL-03`, `BR-EMERG-01`, `BR-EMERG-04`, `BR-FAIL-03`, `UC-INC-01`, `UC-RES-02`, `UC-GATE-02`, `2026-11-28-mvp-decisions-amendment.md`

---

### Lịch sử thay đổi (Revision History / Change Log)

| Revision | Ngày | Tác giả | Người duyệt | Loại thay đổi | Mô tả thay đổi / Jira Key |
| :---: | :---: | :--- | :--- | :--- | :--- |
| `v1.0` | 2026-12-01 | Nguyễn Tường Văn | User Approved Plan | Initial | Khởi tạo đặc tả API cho `SPARK-334` / `SPARK-350` (`US-O05`) |

---

## 1. Tổng quan & Phạm vi nghiệp vụ (Overview & Business Scope)

### 1.1 Mục đích nghiệp vụ (Business Objective)
Cung cấp bộ API chuẩn hóa thuộc quyền sở hữu của **Operation Service** cho phép nhân sự vận hành được phân công tại bãi (**Assigned Operator**) thực hiện:
1. Ghi nhận, điều tra, giải quyết và đóng **Sự cố vận hành** (`REPORTED → IN_REVIEW → RESOLVED → CLOSED`) kèm phân biệt `observationTime` vs `receiptTime`, trạng thái có sẵn bằng chứng (`evidenceAvailable`) và lịch sử bất biến (`immutable history`).
2. Xem xét **Nghi ngờ vi phạm / sai vị trí đỗ** (`SUSPECTED → IN_REVIEW → CONFIRMED | DISMISSED`) dựa trên bằng chứng và lịch sử cấp phát (`allocationHistory`), không đánh đồng reallocation hợp lệ với sai phạm, không tự động xử phạt theo độ tin cậy LPR.
3. Thực hiện **Manual Slot Override có kiểm toán** dưới điều kiện vận hành được duyệt, lưu rõ trạng thái trước và tác động sau.
4. Thực hiện **Khôi phục xung đột đặt chỗ (`Reservation-Conflict Recovery`)** theo ưu tiên/backup/tương thích, loại trừ slot `UNKNOWN` và **tuyệt đối không** đẩy xe đang đỗ hoặc slot không liên quan.

### 1.2 Ranh giới & Consumer (Consumer & Boundary Scope)
- **Bên tiêu thụ:** Operator Web Console (`FE`), Postman/QA Suite (`SPARK-352`).
- **Service sở hữu:** `Operation Service` (`smartpark_operations`).
- **Ranh giới không xâm phạm:**
  - `Facility Service` giữ nguyên quyền sở hữu cấu trúc/slot/maintenance và trạng thái vật lý gốc; `OperationService` đọc thông tin slot qua inward port (`ISiteSlotStatusReader`), không truy vấn chéo `FacilityDb`.
  - Legacy endpoint `/api/operator/sites/{siteId}/incidents` ở `FacilityService` được giữ nguyên để không làm gián đoạn màn hình cũ cho tới khi FE (`SPARK-351`) chuyển sang contract `v1` của `OperationService`.
  - `Payment Service` giữ quyền thực thi hoàn tiền/thu tiền; mọi kết luận vi phạm chỉ áp dụng hỗ trợ, điều chỉnh có chứng cứ hoặc tham chiếu nghĩa vụ đã công bố/duyệt — **tuyệt đối không** tự tạo tiền phạt mới, cẩu xe, cấm cửa hay di dời cưỡng bức.
  - `FR-INC-02` (multi-frame AI violation detection) và `FR-OPS-04/05` (offline cached authorization / queue replay) là **FUTURE — outside MVP**.

### 1.3 Xác thực, Độ tươi & Phân quyền (Authentication, Freshness & Authorization)
- **Cơ chế xác thực:** `Bearer JWT` (chuẩn RFC 6750), xác thực `[Authorize(Roles = "operator")]` ở API.
- **Freshness / Invocation Origin:** **`TOKEN`** (theo `authorization-operation-classification.md`: default cho các thao tác nghiệp vụ đã xác thực không nằm trong 6 `REQUEST` families; chấp nhận stale-claim window tối đa 15 phút của access token).
- **Phạm vi tài nguyên (Assigned-Lot Scope):** Mọi endpoint đều gọi `IOperatorIdentityClient.RequireSiteAsync(siteId, ct)` tới `UserService` (`/api/operators/site-scope?siteId={siteId}`) để xác nhận Operator hiện tại đang được gán hợp lệ cho `siteId` và lấy `TenantId` tương ứng. Truy cập bãi khác hoặc chưa được gán trả `403 Forbidden` (`OPERATOR_LOT_UNASSIGNED`).
- **Manual Slot Override (`FR-INC-06`):** Áp dụng `RequireSiteAsync(siteId)` theo quyết định `2026-11-28-mvp-decisions-amendment.md` §A kết hợp bắt buộc `approvedCondition` hợp lệ, `reason` bắt buộc và ghi nhận audit log đầy đủ.

### 1.4 Chính sách Idempotency & Concurrency
- **Header:** `Idempotency-Key` (tùy chọn nhưng khuyến nghị cho tất cả `POST`/`PATCH` mutating endpoints; tối đa 128 ký tự).
- **Phạm vi duy nhất:** `(site_id, idempotency_key)` trên từng resource table (`operational_incidents`, `violation_findings`, `slot_override_audits`, `conflict_recovery_records`).
- **Hành vi replay:**
  - Nếu tìm thấy bản ghi đã xử lý cùng `siteId` và `idempotencyKey` và khớp payload cốt lõi: trả `200 OK` / `201 Created` với dữ liệu gốc và header `Idempotency-Replayed: true`.
  - Nếu trùng key nhưng khác payload cốt lõi: trả `409 Conflict` (`IDEMPOTENCY_PAYLOAD_MISMATCH`).
- **Concurrency:**
  - Các endpoint chuyển trạng thái (`PATCH .../transition`, `PATCH .../review`, `POST .../conflict-recovery`) hỗ trợ `expectedVersion` (optimistic concurrency token) kết hợp `pg_advisory_xact_lock` trên `siteId` (và plate/vehicle khi liên quan session/reservation). Nếu version lệch → `409 Conflict` (`RESOURCE_VERSION_CONFLICT`).

### 1.5 Bảng truy vết yêu cầu hai chiều (Bi-directional Traceability)

| Mã Yêu cầu | Tài liệu nguồn | Mô tả yêu cầu nghiệp vụ | Ánh xạ trong API Contract |
| :--- | :--- | :--- | :--- |
| `FR-INC-01` | SRS §05, `UC-INC-01` | Ghi nhận incident kèm lot/resource/device/session, observation vs receipt time, evidence availability, handler, immutable history (`REPORTED → IN_REVIEW → RESOLVED → CLOSED`) | `POST/GET /incidents`, `GET /incidents/{id}`, `PATCH /incidents/{id}/transition` |
| `FR-INC-03` | SRS §05, `BR-VIOL-02` | Ghi nhận nghi ngờ wrong-slot dựa trên allocation thực tế; reallocation không phải là violation | `POST /violations` |
| `FR-INC-04` | SRS §05, `BR-VIOL-03` | Review evidence (`SUSPECTED → IN_REVIEW → CONFIRMED \| DISMISSED`), LPR không tự phạt, giới hạn hệ quả cho phép | `PATCH /violations/{id}/review` |
| `FR-INC-06` | SRS §05, `BR-EMERG-01` | Audited manual slot override cho actor được ủy quyền dưới điều kiện được duyệt | `POST /slot-overrides` |
| `FR-OPS-03` | SRS §05, `BR-EMERG-04` | Trạng thái vật lý `UNKNOWN` bị loại khỏi cấp phát/xử phạt tự động cho tới khi có xác minh hợp lệ | `POST /slot-overrides`, `GET /reservation-conflicts`, `POST .../conflict-recovery` |
| `FR-OPS-06` | SRS §05, `BR-FAIL-03` | Khi online service lỗi, ghi nhận trạng thái sự cố/đối soát cục bộ, không báo giả lệnh thiết bị thành công | `POST /incidents` (`OUTAGE_RECONCILIATION`, `isOfflineOutageReport: true`) |
| `FR-RES-09` | SRS §04, `UC-RES-02` | Khôi phục xung đột đặt chỗ theo ưu tiên/tương thích/alternative, không đẩy xe đang đỗ | `GET /reservation-conflicts`, `POST /reservations/{id}/conflict-recovery` |

---

## 2. Đặc tả Hợp đồng Giao diện (Interface Specification)

### 2.1 Danh sách Endpoints

| Method | Path (prefix `/api/v1/sites/{siteId:guid}`) | Mô tả | Trạng thái |
| :--- | :--- | :--- | :--- |
| `POST` | `/incidents` | Ghi nhận sự cố vận hành mới (`REPORTED`) | Proposed / Implementing |
| `GET` | `/incidents` | Danh sách sự cố của bãi (lọc theo `status`, `incidentType`, `hasEvidence`) | Proposed / Implementing |
| `GET` | `/incidents/{incidentId:guid}` | Chi tiết sự cố kèm `history[]` bất biến | Proposed / Implementing |
| `PATCH` | `/incidents/{incidentId:guid}/transition` | Chuyển trạng thái sự cố `REPORTED → IN_REVIEW → RESOLVED → CLOSED` | Proposed / Implementing |
| `POST` | `/violations` | Ghi nhận nghi ngờ vi phạm (`SUSPECTED`) kèm `allocationHistorySnapshot` | Proposed / Implementing |
| `GET` | `/violations` | Danh sách hồ sơ vi phạm của bãi (lọc theo `status`) | Proposed / Implementing |
| `GET` | `/violations/{violationId:guid}` | Chi tiết hồ sơ vi phạm và lịch sử cấp phát | Proposed / Implementing |
| `PATCH` | `/violations/{violationId:guid}/review` | Review kết luận `SUSPECTED → IN_REVIEW → CONFIRMED \| DISMISSED` | Proposed / Implementing |
| `POST` | `/slot-overrides` | Thực hiện manual slot override có kiểm toán | Proposed / Implementing |
| `GET` | `/reservation-conflicts` | Danh sách booking xung đột & các slot thay thế tương thích | Proposed / Implementing |
| `POST` | `/reservations/{reservationId:guid}/conflict-recovery` | Khôi phục xung đột (`ASSIGN_ALTERNATIVE`, `ESCALATE_FACILITY_FAILURE`, `RECORD_TIE_PENDING`) | Proposed / Implementing |

*Tất cả response thành công đều sử dụng phong bì chuẩn của `OperationService`: `{ "success": true, "data": ... }`.*

---

### 2.2 Chi tiết các Endpoint chính

#### A. `POST /api/v1/sites/{siteId:guid}/incidents`
- **Headers:** `Authorization: Bearer <operator-jwt>`, `Idempotency-Key: <optional-string>`
- **Request Body:**
```json
{
  "incidentType": "WRONG_SLOT",
  "slotId": "b1000000-0000-4000-8000-000000000012",
  "deviceId": null,
  "sessionId": "c2000000-0000-4000-8000-000000000044",
  "reservationId": null,
  "observationTime": "2026-12-01T06:15:00Z",
  "receiptTime": "2026-12-01T06:16:10Z",
  "evidenceAvailable": true,
  "evidenceUrl": "https://cdn.smartpark.local/evidence/inc-01.jpg",
  "isOfflineOutageReport": false,
  "assignedTo": null,
  "appealId": null,
  "description": "Vehicle 51A-123.45 parked on slot A-12 instead of assigned slot A-08."
}
```
- **Ràng buộc:**
  - `incidentType` ∈ `{"WRONG_SLOT", "LOST_TICKET", "UNKNOWN_SLOT_STATE", "CHECKOUT_MISMATCH", "RESERVATION_CONFLICT", "OUTAGE_RECONCILIATION", "OTHER"}`.
  - `receiptTime`: nếu bỏ trống, server dùng `clock.GetUtcNow()`. Nếu có `observationTime`, không được lớn hơn `receiptTime` quá 5 phút sai lệch đồng hồ (hoặc `observationTime <= receiptTime`).
  - `sessionId` / `reservationId` nếu truyền vào phải thuộc đúng `(tenantId, siteId)` — sai bãi trả `404` / `403`.
- **Response `201 Created`:** Trả về `OperationalIncidentDto` (`status = "REPORTED"`, `version = 1`, `history` chứa 1 entry khởi tạo).

#### B. `PATCH /api/v1/sites/{siteId:guid}/incidents/{incidentId:guid}/transition`
- **Request Body:**
```json
{
  "targetStatus": "IN_REVIEW",
  "expectedVersion": 1,
  "assignedTo": "d3000000-0000-4000-8000-000000000001",
  "reason": "Assigned operator inspecting gate entry image and slot allocation log.",
  "evidenceAvailable": true,
  "evidenceUrl": null,
  "resolutionNotes": null,
  "appealId": null
}
```
- **Ràng buộc:**
  - Chỉ cho phép chuyển hợp lệ: `REPORTED → IN_REVIEW`, `IN_REVIEW → RESOLVED`, `RESOLVED → CLOSED`. Bỏ qua bước (vd `REPORTED → CLOSED`) hoặc lùi trạng thái trả `409 INVALID_INCIDENT_TRANSITION`.
  - `RESOLVED` và `CLOSED` bắt buộc có `reason` / `resolutionNotes` (không rỗng). `evidenceAvailable = false` vẫn được phép ghi nhận ở mọi trạng thái nhưng luôn giữ nguyên thuộc tính `evidenceAvailable: false` (không được coi thiếu bằng chứng là đã xác minh).
  - Nếu `expectedVersion` không khớp `version` hiện tại → `409 RESOURCE_VERSION_CONFLICT`.

#### C. `POST /api/v1/sites/{siteId:guid}/violations`
- **Request Body:**
```json
{
  "incidentId": "e4000000-0000-4000-8000-000000000001",
  "sessionId": "c2000000-0000-4000-8000-000000000044",
  "reservationId": "f5000000-0000-4000-8000-000000000099",
  "observedSlotId": "b1000000-0000-4000-8000-000000000012",
  "expectedSlotId": "b1000000-0000-4000-8000-000000000008",
  "violationCategory": "WRONG_SLOT_PARKING",
  "observationTime": "2026-12-01T06:15:00Z",
  "evidenceAvailable": true,
  "lprConfidence": 0.92,
  "notes": "Manual inspection observed vehicle in A-12 while allocation shows A-08."
}
```
- **Invariants bắt buộc (`BR-VIOL-02`):**
  - Nếu `reservationId` có `SlotAllocationRow` đang `RESERVED`/`OCCUPIED` (hoặc `ReservationRow.ActiveClaimSlotId`) đúng bằng `observedSlotId` (tức là vehicle đang đỗ tại slot đã được hệ thống reallocate hợp lệ, dù khác `TargetSlotId` ban đầu), API từ chối tạo violation với `422 REALLOCATION_NOT_VIOLATION`.
  - Backend tự chụp `allocationHistorySnapshot` từ `SlotAllocationRow` & `ReservationRow` tại thời điểm ghi nhận.

#### D. `PATCH /api/v1/sites/{siteId:guid}/violations/{violationId:guid}/review`
- **Request Body:**
```json
{
  "targetStatus": "CONFIRMED",
  "expectedVersion": 1,
  "reason": "Verified entry photo and manual inspection confirming occupancy of reserved slot A-12.",
  "permittedConsequence": "DOCUMENTED_CORRECTION",
  "publishedObligationRef": "POLICY-WRONG-SLOT-REV-1"
}
```
- **Invariants bắt buộc (`BR-VIOL-03`, `FR-INC-04`):**
  - Hợp lệ: `SUSPECTED → IN_REVIEW`, `IN_REVIEW → CONFIRMED`, `IN_REVIEW → DISMISSED`.
  - Khi `targetStatus = "CONFIRMED"`:
    - `evidenceAvailable` bắt buộc phải là `true` (thiếu bằng chứng → `422 EVIDENCE_REQUIRED_FOR_CONFIRMATION`).
    - `permittedConsequence` chỉ được thuộc `{"NONE", "ASSISTANCE_PROVIDED", "DOCUMENTED_CORRECTION", "PUBLISHED_OBLIGATION_APPLIED"}`. Mọi giá trị ngoài danh sách (ví dụ `FINE`, `TOW`, `BAN`, `FORCED_RELOCATION`) bị từ chối với `400 VALIDATION_ERROR`.
    - Không cho phép dùng `lprConfidence` làm lý do tự xác nhận; bắt buộc có `reason` mô tả xác minh của con người.

#### E. `POST /api/v1/sites/{siteId:guid}/slot-overrides`
- **Request Body:**
```json
{
  "slotId": "b1000000-0000-4000-8000-000000000012",
  "approvedCondition": "UNKNOWN_SLOT_RECOVERY",
  "reason": "Physical inspection confirmed slot A-12 is free after sensor timeout.",
  "incidentId": "e4000000-0000-4000-8000-000000000001",
  "reservationId": null,
  "sessionId": null,
  "targetPhysicalVerifiedState": "AVAILABLE"
}
```
- **Ràng buộc (`FR-INC-06`, `BR-EMERG-01`, `BR-EMERG-04`):**
  - `approvedCondition` ∈ `{"ALLOCATION_CONFLICT", "UNKNOWN_SLOT_RECOVERY", "EMERGENCY_CORRECTION", "GATE_MISMATCH_RECOVERY"}`.
  - Không được ghi đè để chiếm slot đang có `ParkingSessionRow` mở (`ExitTime == null`) hoặc slot đang được `FacilityService` đánh dấu `OCCUPIED` bởi xe khác → `409 OCCUPIED_SLOT_NON_DISPLACEMENT`.
  - Mọi override thành công đều ghi bản ghi bất biến vào `slot_override_audits` và bắn `OperationsGateAuditV1` qua Outbox.

#### F. `GET /api/v1/sites/{siteId:guid}/reservation-conflicts` & `POST /api/v1/sites/{siteId:guid}/reservations/{reservationId:guid}/conflict-recovery`
- **`GET /reservation-conflicts`:**
  - Trả về danh sách các reservation trạng thái `CONFIRMED` / `ALLOCATED` đang có dấu hiệu xung đột (slot `ActiveClaimSlotId ?? TargetSlotId` đang bị session khác chiếm, hoặc trạng thái vật lý tại Facility là `UNKNOWN`/`MAINTENANCE`/`UNAVAILABLE`, hoặc có cùng xung đột tranh chấp), kèm danh sách `compatibleAlternatives[]` (đã loại trừ slot `OCCUPIED`, `UNKNOWN`, `MAINTENANCE`, `UNAVAILABLE`, và slot đã có claim trùng khoảng thời gian).
- **`POST /reservations/{reservationId:guid}/conflict-recovery` Request Body:**
```json
{
  "action": "ASSIGN_ALTERNATIVE",
  "candidateSlotId": "b1000000-0000-4000-8000-000000000020",
  "incidentId": "e4000000-0000-4000-8000-000000000001",
  "expectedVersion": 2,
  "reason": "Original slot A-08 occupied by overstaying walk-in; reassigned to compatible A-20."
}
```
- **Invariants (`FR-RES-09`, `UC-RES-02`):**
  - `action` ∈ `{"ASSIGN_ALTERNATIVE", "ESCALATE_FACILITY_FAILURE", "RECORD_TIE_PENDING"}`.
  - Khi `ASSIGN_ALTERNATIVE`: kiểm tra slot ứng viên không `UNKNOWN`, không `OCCUPIED`, tương thích `VehicleType`, và qua `ReservationAvailability.Evaluate` không đè claim khác; cập nhật `ReservationRow.ActiveClaimSlotId = candidateSlotId` (**giữ nguyên `TargetSlotId` gốc**), đóng `SlotAllocationRow` cũ (nếu có) thành `RELEASED` và tạo `SlotAllocationRow` mới `RESERVED`.
  - Khi `ESCALATE_FACILITY_FAILURE`: chuyển reservation sang `CANCELLED`, nhả `ActiveClaimSlotId`, ghi `ReservationCancellationEvidence` với lý do `FACILITY_FAILURE` (không phạt voluntary count, giữ quyền refund cho Driver).

---

## 3. Ma trận Mã lỗi (Error Catalogue)

| HTTP Status | Machine Code | Nguyên nhân |
| :---: | :--- | :--- |
| `400` | `VALIDATION_ERROR` | Dữ liệu đầu vào thiếu, sai định dạng, enum không hợp lệ hoặc vượt độ dài |
| `401` | `UNAUTHENTICATED` | Thiếu hoặc sai Bearer JWT |
| `403` | `OPERATOR_LOT_UNASSIGNED` | Operator không được phân công quản lý `siteId` tương ứng |
| `404` | `INCIDENT_NOT_FOUND` / `VIOLATION_NOT_FOUND` / `RESERVATION_NOT_FOUND` / `SESSION_NOT_FOUND` | Không tìm thấy bản ghi trong phạm vi `(tenantId, siteId)` |
| `409` | `INVALID_INCIDENT_TRANSITION` / `INVALID_VIOLATION_TRANSITION` | Chuyển trạng thái không đúng state machine |
| `409` | `RESOURCE_VERSION_CONFLICT` | `expectedVersion` lệch (concurrent actor conflict) |
| `409` | `IDEMPOTENCY_PAYLOAD_MISMATCH` | Dùng lại `Idempotency-Key` với payload khác |
| `409` | `OCCUPIED_SLOT_NON_DISPLACEMENT` | Cố tình gán đè hoặc đẩy xe đang chiếm slot hợp pháp |
| `409` | `UNKNOWN_SLOT_EXCLUDED` | Slot đang ở trạng thái `UNKNOWN` không được dùng cho automatic/alternative allocation |
| `422` | `REALLOCATION_NOT_VIOLATION` | Slot quan sát là slot reallocate hợp lệ của chính reservation đó |
| `422` | `EVIDENCE_REQUIRED_FOR_CONFIRMATION` | Xác nhận vi phạm (`CONFIRMED`) khi `evidenceAvailable = false` |
| `503` | `FACILITY_UNAVAILABLE` / `IDENTITY_UNAVAILABLE` / `AUDIT_PUBLISHING_UNAVAILABLE` | Dịch vụ phụ thuộc không sẵn sàng (fail-closed) |

---

## 4. Yêu cầu Phi chức năng & Kiểm thử (NFRs & Verification)

- Sử dụng `ILogger<T>` có cấu trúc cho mọi thao tác ghi nhận/chuyển trạng thái/override/recovery; **tuyệt đối không** log secrets, bearer tokens hay nội dung ảnh thô.
- Toàn bộ mutating operations chạy trong UoW transaction với `IOperationsConcurrency.LockSiteAsync(siteId)` (và `LockVehicleAsync` khi chạm reservation/session) + `IOperationsAuditPublisher` qua EF Outbox.
- Kiểm thử Unit/Integration đầy đủ cho Happy Path, Cross-Lot Denial, Missing Evidence, Reallocation False-Positive Guard, Non-Displacement, `UNKNOWN` Exclusion, Idempotency Replay và Version Concurrency.
