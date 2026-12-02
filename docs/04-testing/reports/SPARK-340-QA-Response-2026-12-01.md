# SPARK-340 / SPARK-370 — Phản Hồi Kết Quả QA & Cập Nhật Khắc Phục (01/12/2026)

- **Gửi tới:** QA / Tester (Tạ Ngọc Hoàng Phan)
- **Từ:** Dev / Tech Lead (`SPARK-340`)
- **Branch / Feature PR:** `feat/SPARK-340-admin-platform-policies` (PR [#119](https://github.com/Quangthm/Mock-Project-Smart-Parking/pull/119))
- **Tham chiếu QA Report:** `SPARK-370` (Run `QA-20261130-051dd30`, Report PR [#123](https://github.com/Quangthm/Mock-Project-Smart-Parking/pull/123)), Bug `SPARK-414` (`SP340 F01`)

Cảm ơn bạn đã thực hiện đợt kiểm thử rất chi tiết và chuẩn xác trên candidate `051dd30b`. Dưới đây là tổng hợp **kết quả xử lý bug `SPARK-414`**, **quyết định chốt (disposition) cho 6 điểm `D01`–`D06`**, và **trạng thái 2 blocker `B01`–`B02` + `85 NotExecuted`** để bạn tiến hành retest.

---

## 1. Xử lý Bug `SPARK-414` (`SP340 F01`) — ĐÃ FIX

- **Xác nhận nguyên nhân gốc:** Chính xác như bạn điều tra. Khi merge `SPARK-267` từ `develop`, [Program.cs](../../../src/Services/PaymentService/SmartParking.PaymentService.API/Program.cs) bật `app.UsePaymentApiErrorResponses()` trong [PaymentApiErrorExtensions.cs](../../../src/Services/PaymentService/SmartParking.PaymentService.API/Extensions/PaymentApiErrorExtensions.cs). Middleware `app.UseStatusCodePages(...)` đã chặn response `404` (từ `[NonController]` trên `/api/v1/admin/integrations/payment`) và ghi JSON envelope `NOT_FOUND` kèm `Content-Type: application/json`, trong khi TestServer cũ ở `AdminPaymentIntegrationTests.cs` chưa gắn `AddPaymentApiErrorResponses()` / `UsePaymentApiErrorResponses()`.
- **Thay đổi đã triển khai:**
  1. **`PaymentApiErrorExtensions.cs` (`UsePaymentApiErrorResponses`):** Bỏ qua status-code JSON body khi `StatusCode == 404` trên đường dẫn `/api/v1/admin/integrations/payment` — khôi phục đúng hợp đồng **Amendment `P1-R1`** (HTTP `404`, `0 bytes` empty body, **không có `Content-Type`**) trên runtime pipeline thật. Các route `404`/lỗi khác của `PaymentService` vẫn giữ nguyên JSON envelope của `SPARK-267`.
  2. **`AdminPaymentIntegrationTests.cs` (`BuildAdminHost`):** Đã gắn đầy đủ `services.AddPaymentApiErrorResponses()` và `app.UsePaymentApiErrorResponses()` vào TestServer host cho toàn bộ **39 cases Deferred** (6 roles × 6 HTTP methods + 2 malformed PUT + discovery), đồng thời thêm test `UnrelatedUnknownRoute_StillUsesPaymentErrorEnvelope_UnderRealPipeline` chứng minh các route lạ khác của Payment vẫn trả JSON `404 NOT_FOUND`.
- **Phạm vi retest đề nghị cho `SPARK-414`:**
  - Chạy lại **Folder `02 - Payment Admin Deferred Lock`** (2 requests `GET` & `PUT /api/v1/admin/integrations/payment`) trên runtime `PaymentService` sau khi build image mới → kỳ vọng **HTTP `404`, body `0 bytes`, không có `Content-Type`**.
  - Kiểm tra lại một route 404 bất kỳ khác của Payment (hoặc run `PaymentApiErrorHandlingTests`) để chắc chắn JSON error envelope của `SPARK-267` không bị ảnh hưởng.
  - Kiểm tra nhanh UI tab **Integrations** vẫn giữ thẻ tĩnh `Payment configuration deferred` và 0 request tới Payment Admin.

---

## 2. Quyết định chốt (Disposition) cho `D01` – `D06`

Cả 6 điểm bạn phát hiện đều là **sai lệch mô tả trong file Test Guide (`051dd30b`) so với API Design v1.6 & code thực tế** — không phải lỗi nghiệp vụ, trừ **`D05`** đã được cải thiện thêm câu thông báo rõ hơn trên FE theo đúng kỳ vọng UX:

| Mã | Nội dung phát hiện | Disposition chính thức | Hành động đã làm |
|---|---|---|---|
| **D01** | Default `20` vẫn lưu được khi bounds là `25–60` | **Giữ nguyên code theo API Design v1.6 (`§4 POLICY_BOUNDS_VIOLATED`).** `overrideBounds` là biên giới hạn áp cho **Owner Site Override**, không ràng buộc Platform `defaultValue` phải nằm trong `overrideBounds`. | Sửa lại [SPARK-340-branch-verification-test-guide.md](../test-plans/SPARK-340-branch-verification-test-guide.md) mô tả đúng quy tắc validation của Design v1.6. |
| **D02** | Guide ghi `CLAMPED`, nhưng resolver trả `503` | **Giữ nguyên code (Fail-closed `503` là ĐÚNG THIẾT KẾ).** `ReservationPolicyResolver.Resolve` chủ đích từ chối các Site override nằm ngoài approved bounds với `503 RESERVATION_POLICY_UNAVAILABLE` để không âm thầm áp dụng sai chính sách. | Xóa từ `CLAMPED` trong Test Guide, ghi rõ cơ chế fail-closed `503 RESERVATION_POLICY_UNAVAILABLE`. |
| **D03** | Notification UI thành công không có nút `Refresh` | **Giữ nguyên UI (`IntegrationSettingsView.tsx`).** Khi load thành công chỉ hiển thị 4 kênh read-only; nút `Retry` chỉ hiện khi load lỗi. | Bỏ yêu cầu nút `Refresh` trong Test Guide, mô tả đúng behavior hiện có. |
| **D04** | Scope filter chỉ có `ALL`/`PLATFORM`, published rows không mở modal chi tiết | **Giữ nguyên UI (`AdminPolicyConsole.tsx`).** Filter Status đúng là `ALL/DRAFT/SCHEDULED/CURRENT/SUPERSEDED`, Scope là `ALL/PLATFORM`, cột `Actions` của bản đã publish hiển thị `—` (read-only). Chi tiết từng revision vẫn hỗ trợ qua API `GET /api/v1/admin/policies/operations/revisions/{id}`. | Cập nhật lại chính xác tên enum filter và hành vi bảng lịch sử trong Test Guide. |
| **D05** | Empty Tenant chỉ hiện câu chung *"Select a parking site..."* | **Cải thiện thêm câu thông báo rõ trên FE (`EffectivePolicyView.tsx`).** Vẫn giữ disable nút `Evaluate`, đồng thời khi `tenantId && sites.length === 0` UI hiển thị rõ: *"No parking sites are available for the selected tenant. Choose another tenant or reset to platform."* | Đã sửa `EffectivePolicyView.tsx`, thêm unit test Vitest, và đồng bộ câu chữ trong Test Guide. |
| **D06** | Guide ghi `11` overridable keys (source có `10`), lệch tên route/table | **Lỗi soạn thảo trong Test Guide.** Thực tế đúng chuẩn v1.6 là **10 overridable keys**, route draft là `POST /draft` & `PUT /draft/{id}` (alias `/drafts`), và bảng trong `operations-db` là `operational_policies`. | Đã sửa đồng bộ toàn bộ Test Guide (kể cả câu SQL cleanup từ `policy_revisions` → `operational_policies`). |

---

## 3. Về các Blocker `B01`, `B02` và `85 NotExecuted`

- **`B01` (Folder 04 — Booking Snapshot 10 requests):** Xác nhận giữ trạng thái **`BLOCKED`** do phụ thuộc cấu hình runtime **`SPARK-273` / U19** (`ReservationAdmission:Enabled=true` + RSA S2S keys). Đồng thời ghi nhận lưu ý route cũ `/api/reservation-terms` (`404`) trên collection để tách riêng khi mở phạm vi tích hợp `SPARK-273`.
- **`B02` (Demo Checkout UI):** Đây là regression check của PR `#117` (ngoài scope chính `SPARK-340`). Việc QA cần bật `SMARTPARK_PAYOS_ENABLE_DEMO_BYPASS=true` trên môi trường Payment QA chính nếu muốn kiểm chứng E2E UI; phần API tích hợp giữa `PayOsWebhookSimulatorAdapter` và `ICheckoutSigningBindings` của `SPARK-340` đã được chứng minh chạy đúng (`2` đơn `PAID/SUCCESS`).
- **`85 NotExecuted`:** Xác nhận toàn bộ 85 tests này là tests tích hợp DB/RabbitMQ/Structure đòi hỏi disposable fixtures riêng của các epic khác; toàn bộ các unit/in-memory tests và **12 PostgreSQL concurrency tests của `SPARK-340`** (`9 Payment + 3 Operation`) đều đã chạy và `PASS` 100% (`0 Failed`).

---

## 4. Hành động tiếp theo để đóng `SPARK-414` & `SPARK-370`

1. Rebuild container `payment-service` và `frontend` từ commit mới nhất trên nhánh `feat/SPARK-340-admin-platform-policies` (PR [#119](https://github.com/Quangthm/Mock-Project-Smart-Parking/pull/119)).
2. Retest **`SPARK-414`**: Folder `02 - Payment Admin Deferred Lock` (`GET`/`PUT` trả empty `404`, `0 bytes`, không có `Content-Type`), đồng thời xác nhận UI tab **Integrations** giữ nguyên `Deferred` và **Empty Tenant** ở tab **Effective Policy** hiển thị thông báo rõ ràng (`D05`).
3. Đối chiếu lại phần mô tả `D01`–`D06` với bản [SPARK-340-branch-verification-test-guide.md](../test-plans/SPARK-340-branch-verification-test-guide.md) vừa cập nhật.
