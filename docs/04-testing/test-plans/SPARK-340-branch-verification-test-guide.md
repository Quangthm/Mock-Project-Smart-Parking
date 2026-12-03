# SPARK-340 Branch Verification — Test Guide Toàn Diện Cho Tester / QA

- **Jira:** `SPARK-340` (`SPARK-368` Backend / `SPARK-369` Frontend / `SPARK-370` QA & Verification) — `[US-A02] Admin — Configure Platform Policy Bounds, Effective Policy Simulation and Authorized Integration Settings`
- **Branch:** `feat/SPARK-340-admin-platform-policies` (đã merge sạch mới nhất với `origin/develop` tại `5934ea04`, 0 conflict)
- **Pull Request:** https://github.com/Quangthm/Mock-Project-Smart-Parking/pull/119 (`develop` ← `feat/SPARK-340-admin-platform-policies`)
- **Đối tượng sử dụng:** QA / Tester kiểm thử từ Automated Tests (BE Unit/Integration + PostgreSQL Concurrency + FE Node/Vitest) → Database Verification → Postman / Newman API (50 requests) → FE + BE Localhost (`http://localhost:5173`) → Regression sau khi merge `develop`
- **Cập nhật:** 2026-12-01 *(Đã sửa đồng bộ sau khi fix `SPARK-414`, làm rõ thông báo `D05` trên FE, và căn chỉnh toàn bộ `D01`–`D06` khớp 100% với API Design v1.6 + Code)*

> **Bảo mật:** Tài liệu này không chứa mật khẩu, JWT key hay connection string thật. Thay các placeholder `<local-...>` bằng giá trị trong môi trường local riêng của bạn; tuyệt đối không commit file `.env` hoặc Postman environment chứa token/secret thật.

---

## 1. Phạm vi chức năng chính cần kiểm thử (`SPARK-340`)

| Hạng mục | Nội dung cốt lõi đã triển khai |
|---|---|
| **A. Platform Operational Policy Lifecycle (`OperationService :5055`)** | Quản lý vòng đời chính sách vận hành cấp Platform (`/api/v1/admin/policies/operations/*`): đọc danh mục **14 tham số chuẩn** (`catalogue`) kèm `Platform Default`, cờ `isOverridableByOwner` (true với **10 tham số vận hành**, false với **4 tham số chống lạm dụng**) và khung giới hạn `overrideBound` (`minimum` / `maximum` cho tối đa **10 tham số cho phép Owner ghi đè**), múi giờ bắt buộc `Asia/Ho_Chi_Minh`. Hỗ trợ tạo bản nháp (`POST /draft`, alias `/drafts`), cập nhật bản nháp có kiểm soát đồng thời lạc quan qua `If-Match` / `expectedUpdatedAt` (`PUT /draft/{id}`, alias `/drafts/{id}`), kích hoạt ngay hoặc hẹn lịch tương lai (`POST /revisions/{id}/activate`) với ràng buộc PostgreSQL GiST exclusion (`operational_policy_effective_scope`) trên bảng `operational_policies` chống chồng lấn khoảng hiệu lực (`409 OVERLAPPING_POLICY_INTERVAL`), và tra cứu lịch sử/chi tiết phiên bản (`GET /revisions`, `GET /revisions/{id}`). |
| **B. Effective Policy Simulation & Named Tenant/Site Directory (`OperationService :5055` + `FacilityService :5045`)** | Mô phỏng chính sách hiệu lực tại một thời điểm bất kỳ (`GET /api/v1/admin/policies/operations/effective`) cho phạm vi **Platform** hoặc phạm vi **Site cụ thể** (`tenantId` + `siteId`), trả rõ nguồn từng tham số (`PLATFORM_DEFAULT`, `SITE_OVERRIDE`). Lưu ý kiến trúc **fail-closed**: nếu một Site đang có giá trị override nằm ngoài `overrideBounds` của Platform được duyệt, `ReservationPolicyResolver` từ chối với **`503 RESERVATION_POLICY_UNAVAILABLE`** thay vì tự ý clamp ngầm. Cải tiến UX (`EX-06`): bổ sung API `GET /api/v1/admin/facility-directory` trên `FacilityService` (`AsNoTracking`, loại bỏ bản ghi xóa mềm, sắp xếp theo `Name` rồi `Code`, không lộ email/SĐT) để hiển thị **Dropdown chọn theo Tên + Mã Code** của Tenant và Parking Site có lọc chéo tự động thay vì bắt nhập UUID thủ công. |
| **C. PayOS-Only MVP Lock (`Amendment P1-R1` — `PaymentService :5065` & FE)** | Theo quyết định khóa cấu hình PayOS cho bản MVP (`P1-R1`): gắn `[NonController]` lên `AdminPaymentIntegrationController` để loại bỏ hoàn toàn `GET/PUT /api/v1/admin/integrations/payment` khỏi MVC discovery (và bỏ qua status-code JSON wrapper trên đúng đường dẫn này trong `PaymentApiErrorExtensions` để mọi request trả về **`404 Not Found` với body rỗng `0 bytes` và không có `Content-Type`**, 0 tác động lên DB/history/outbound HTTP — fix `SPARK-414`). Trên FE (`IntegrationSettingsView.tsx`), thẻ Payment Gateway (`PayOS`) hiển thị thông báo tĩnh **`Payment configuration deferred`** / **`PayOS configuration is unavailable in this MVP.`**, không có form nhập key, không có nút Save, và tạo **0 request** tới Payment Admin API khi mở/chuyển tab. |
| **D. Notification Channels Read-Only Inspection (`NotificationAuditService :5068`)** | Endpoint `GET /api/v1/admin/integrations/notifications` xác thực JWT RS256/JWKS nghiêm ngặt từ `UserService` (chặn demo issuer/audience, yêu cầu claim `sub`, `account_id`, `role="admin"`, trả `503 AUTHENTICATION_KEYS_UNAVAILABLE` khi JWKS sập). Trả về trạng thái chỉ đọc của đúng **4 kênh thông báo** theo thứ tự cố định: **`EMAIL`**, **`SMS`**, **`PUSH`**, **`IN_APP`** kèm `deliveryMode`/`provider`, `status`, `isReady`, và mô tả kênh. |

**Các commit nền tảng trên nhánh:**
- `81822a01` `docs(policy): consolidate SPARK-340 reports and evidence [SPARK-340]`
- `f8df2c89` `chore(policy): merge develop into integration/SPARK-340-mvp-lock [SPARK-340]`
- `fc63535f` `fix(payment): defer PayOS admin configuration for MVP [SPARK-340]` (`Amendment P1-R1`)
- `7e35e5d8` `feat(policy): use named tenant and site dropdowns in effective policy simulation [SPARK-369]` (`EX-06`)
- `4a394fa5` `chore(policy): merge latest develop into SPARK-340 [SPARK-340]`
- `c5008d8e` `docs(policy): reconcile session log and report with Draft PR #119 [SPARK-340]`
- `bc121047` `chore(policy): merge latest develop into feat/SPARK-340-admin-platform-policies [SPARK-340]`
- `051dd30b` `docs(policy): add comprehensive branch verification test guide for tester [SPARK-340]`

---

## 2. Điều kiện tiên quyết & Thiết lập môi trường

### 2.1 Khởi động Infrastructure & Application Stack trên Docker
Tất cả lệnh chạy từ thư mục gốc repository:
`D:\My file\FA26 - OJT FSoft\Mock Project OJT\Mock-Project-Smart-Parking`

```powershell
# 1. Khởi động hạ tầng DB, Redis, RabbitMQ
docker compose --project-name smartpark-schema --env-file .env -f compose.schema-integration.yml up -d

# 2. Build & khởi động toàn bộ ứng dụng Backend + Frontend
docker compose --env-file .env -f compose.app.yml up -d --build
```

**Bảng cổng dịch vụ (Localhost Ports):**

| Dịch vụ | URL Localhost | Database / Host Port | Vai trò trong `SPARK-340` |
|---|---|---|---|
| `Frontend (Vite)` | `http://localhost:5173` | — | Giao diện Admin → **System Configuration** (3 tab) |
| `UserService` | `http://localhost:5035` | `user-db` (`5441`) | Đăng nhập lấy JWT RS256 & cung cấp `/.well-known/jwks.json` |
| `FacilityService` | `http://localhost:5045` | `facility-db` (`5442`) | `GET /api/v1/admin/facility-directory` (Danh mục Tên/Mã Tenant & Site) |
| `OperationService` | `http://localhost:5055` | `operations-db` (`5443`) | Toàn bộ API `/api/v1/admin/policies/operations/*` |
| `PaymentService` | `http://localhost:5065` | `payment-db` (`5444`) | Route khóa MVP `/api/v1/admin/integrations/payment` → `404` rỗng & `checkout_signing_bindings` |
| `NotificationAuditService` | `http://localhost:5068` | `notification-db` (`5445`) | `GET /api/v1/admin/integrations/notifications` (4 kênh thông báo) |

Kiểm tra nhanh trạng thái `/health` của các service trước khi test:

```powershell
foreach ($port in 5035, 5045, 5055, 5065, 5068) {
    curl.exe -s -o NUL -w "Port $port -> HTTP %{http_code}`n" "http://localhost:$port/health"
}
curl.exe -s -o NUL -w "Frontend 5173 -> HTTP %{http_code}`n" "http://localhost:5173/"
```
- **Kết quả kỳ vọng:** Tất cả 6 dòng đều in ra `HTTP 200`.

### 2.2 Kiểm tra Schema Database (`operations-db` & `payment-db`) — Chỉ đọc
Chạy lệnh kiểm tra nhanh để chắc chắn volume DB local đã có đủ bảng/cột cho `SPARK-340`:

```powershell
# 1. Kiểm tra bảng operational_policies và GiST exclusion constraint trong operations-db
docker exec smartpark-schema-operations-db-1 psql -U smartpark_operations -d smartpark_operations -c "
SELECT id, version, is_active, tenant_id, site_id, effective_from, effective_until
FROM operational_policies
WHERE tenant_id IS NULL AND site_id IS NULL
ORDER BY version DESC
LIMIT 5;"

# 2. Kiểm tra bảng checkout_signing_bindings trong payment-db
docker exec smartpark-schema-payment-db-1 psql -U smartpark_payment -d smartpark_payment -c "
SELECT to_regclass('public.checkout_signing_bindings') AS binding_table;"
```
- **Kết quả kỳ vọng:** `operations-db` có ít nhất 1 dòng Platform Policy đang active (`is_active = t`, `effective_until IS NULL`) trong bảng `operational_policies`; `payment-db` trả về `binding_table = checkout_signing_bindings`.

### 2.3 Tài khoản Test & Lưu ý khi Seed Site Policy mới
- **Admin:** `admin@smartpark.local` (Mật khẩu trong `.env` → `SMARTPARK_ADMIN_PASSWORD`, mặc định local thường là `SmartPark@123`)
- **Owner:** `owner@smartpark.local` (`SMARTPARK_OWNER_PASSWORD`)
- **Operator:** `operator@smartpark.local` (`SMARTPARK_OPERATOR_PASSWORD`)
- **Driver:** `driver@gmail.com` hoặc `driver@smartpark.local` (`SMARTPARK_DRIVER_PASSWORD`)

> **Lưu ý khi tạo Parking Site mới để test Effective Policy Simulation:**
> Nếu bạn vừa tạo một bãi xe mới nhưng Owner chưa publish bản Operational Policy đầu tiên cho bãi xe đó, khi chọn bãi xe đó ở tab **Effective Policy** hệ thống sẽ trả về lỗi đúng thiết kế `404 POLICY_NOT_FOUND` (*"This site has no active policy revision at that time. The lot owner must publish an initial revision to establish an effective policy."*).
> Để khởi tạo nhanh bản policy ban đầu cho một site mới tạo (hoặc Owner vào màn hình **Owner → Policies** để Publish), có thể chạy script có sẵn:
> ```powershell
> .\scripts\seed-site-reservation-policy.ps1 -SiteId "<SITE_UUID>"
> ```

---

## 3. Kiểm thử tự động (Automated Verification — BE & FE)

Tester hoặc Dev có thể chạy toàn bộ các lệnh kiểm thử tự động dưới đây từ thư mục gốc repository (không cần bật Docker app stack đối với các bài unit/in-memory test A1–A5, A8–A10):

| # | Hạng mục | Lệnh thực thi | Ghi chú về kết quả & Prerequisites |
|---|---|---|---|
| **A1** | Build toàn bộ Solution BE | `dotnet build SmartParking.slnx --nologo -m:1` | `Build succeeded`, **0 Error(s)** |
| **A2** | Unit & Integration Tests — `PaymentService` (bao gồm `AdminPaymentIntegrationTests` dùng full middleware `UsePaymentApiErrorResponses`, Webhook rotation, Demo Bypass) | `dotnet test tests/Services/SmartParking.PaymentService.Tests/SmartParking.PaymentService.Tests.csproj --no-build --nologo` | **0 Failed** (14–20 DB tests skip nếu chạy offline chưa bật disposable DB fixture) |
| **A3** | Unit & Integration Tests — `OperationService` (14-key Catalogue, Draft/Activate, 10-key Bounds, Effective Resolution) | `dotnet test tests/Services/SmartParking.OperationService.Tests/SmartParking.OperationService.Tests.csproj --no-build --nologo` | **0 Failed** (39–42 DB/vhost tests skip nếu chạy offline) |
| **A4** | Unit & Integration Tests — `NotificationAuditService` (4 Notification Channels, Strict RS256/JWKS 401/403/503) | `dotnet test tests/Services/SmartParking.NotificationAuditService.Tests/SmartParking.NotificationAuditService.Tests.csproj --no-build --nologo` | **PASS — 271 passed, 0 failed, 0 skipped** |
| **A5** | Unit & Integration Tests — `FacilityService` (Bao gồm 7 endpoint tests cho `GET /api/v1/admin/facility-directory` của `EX-06`) | `dotnet test tests/Services/SmartParking.FacilityService.Tests/SmartParking.FacilityService.Tests.csproj --no-build --nologo` | **PASS — 252 passed, 0 failed** (32 structure DB tests skip khi chạy offline) |
| **A6** | Real PostgreSQL Concurrency — `PaymentService` *(yêu cầu `payment-db` đang chạy)* | `dotnet test tests/Services/SmartParking.PaymentService.Tests/SmartParking.PaymentService.Tests.csproj --no-build --nologo --filter "FullyQualifiedName~PaymentIntegrationPostgresConcurrencyTests"` | **PASS — 9/9 passed, 0 failed** (Fixture tự tạo và dọn DB tạm, không đụng app DB) |
| **A7** | Real PostgreSQL Concurrency — `OperationService` *(yêu cầu `operations-db` đang chạy)* | `dotnet test tests/Services/SmartParking.OperationService.Tests/SmartParking.OperationService.Tests.csproj --no-build --nologo --filter "FullyQualifiedName~PlatformPolicyPostgresConcurrencyTests"` | **PASS — 3/3 passed, 0 failed** (Kiểm chứng GiST exclusion & optimistic concurrency trên Postgres thật) |
| **A8** | Frontend Production Build | `npm --prefix FE run build` | `✓ built`, exit code **`0`** |
| **A9** | Frontend Node & Postman Contract Tests (`SPARK-340` + Owner Policy + Payment Checkout) | `node --test tests/frontend/admin-platform-policies.test.cjs tests/postman/spark340-collection.test.cjs tests/frontend/owner-operational-policy.test.cjs tests/frontend/payment-checkout.test.cjs` | **PASS — 56/56 passed, 0 failed** |
| **A10** | Frontend Vitest Component Suite (`IntegrationSettingsView`, `EffectivePolicyView` dropdowns + empty-tenant message, tab navigation) | `Push-Location FE; node "./node_modules/vitest/vitest.mjs" run spark340-integration-settings; Pop-Location` | **PASS — 9/9 passed, 0 failed** |

---

## 4. Kiểm thử API bằng Postman / Newman (50 Active Requests)

### 4.1 Import Collection & Khởi tạo Private Environment
1. **Collection:** [SPARK-340-Admin-Platform-Policies.postman_collection.json](file:///d:/My%20file/FA26%20-%20OJT%20FSoft/Mock%20Project%20OJT/Mock-Project-Smart-Parking/docs/04-testing/postman/SPARK-340-Admin-Platform-Policies.postman_collection.json)
2. **Environment mẫu:** [SPARK-340-Admin-Platform-Policies.postman_environment.example.json](file:///d:/My%20file/FA26%20-%20OJT%20FSoft/Mock%20Project%20OJT/Mock-Project-Smart-Parking/docs/04-testing/postman/SPARK-340-Admin-Platform-Policies.postman_environment.example.json)
3. **Cách lấy nhanh 3 JWT Token (`admin_token`, `owner_token`, `driver_token`) bằng PowerShell:**
   *(Nếu `.env` đang bật Turnstile, đặt tạm `SMARTPARK_TURNSTILE_ENABLED=false` khi lấy token qua API)*
   ```powershell
   function Get-SmartParkToken($email, $password) {
       $body = @{ email = $email; password = $password; turnstileToken = $null } | ConvertTo-Json
       (Invoke-RestMethod -Method Post -Uri "http://localhost:5035/api/auth/login" `
           -ContentType "application/json" -Body $body).data.accessToken
   }

   $adminToken  = Get-SmartParkToken "admin@smartpark.local" "<ADMIN_PASSWORD>"
   $ownerToken  = Get-SmartParkToken "owner@smartpark.local" "<OWNER_PASSWORD>"
   $driverToken = Get-SmartParkToken "driver@gmail.com"      "<DRIVER_PASSWORD>"
   ```
4. Copy file environment mẫu ra thư mục tạm ngoài Git (hoặc Duplicate trong Postman UI) và điền `admin_token`, `owner_token`, `driver_token`, cùng `tenant_id` (`a0000000-0000-4000-8000-000000000001`) và `site_id` (`b0000000-0000-4000-8000-000000000001`). **Để trống** toàn bộ các biến `payment_test_*`.

### 4.2 Ma trận kiểm tra 6 Folder trong Collection (50 Requests)

| Folder | Số Request | Nội dung kiểm tra & Kỳ vọng PASS |
|---|---|---|
| **00 - RBAC Matrix** | `8` | Kiểm tra ma trận phân quyền trên `GET /api/v1/admin/policies/operations/catalogue` và `GET /api/v1/admin/integrations/notifications`:<br>• Anonymous (không token) → **`401 Unauthorized`**<br>• Driver token → **`403 Forbidden`**<br>• Owner token → **`403 Forbidden`**<br>• Admin token → **`200 OK`** |
| **01 - Operation Policies Lifecycle** | `18` | • `GET /catalogue`: trả đủ **14 tham số** với kiểu dữ liệu, đơn vị, `isOverridableByOwner` (`true` cho 10 key vận hành, `false` cho 4 key chống lạm dụng) và `overrideBound` (`null` hoặc `{ minimum, maximum }`).<br>• `POST /draft` (alias `/drafts`): tạo bản `DRAFT` mới trả **`201 Created`**.<br>• **4 case Negative F8 (`arrivalLateToleranceEnabled`):** Gửi `arrivalLateToleranceEnabled: true` hoặc `false` khi tạo/sửa Platform Draft đều bị chặn với **`400 VALIDATION_FAILED`** (cờ này chỉ dành cho cấp Site).<br>• Validation lỗi bounds (`min > max`, ngoài 10 overridable keys, không biểu diễn được theo đơn vị giờ/ngày, `ARRIVAL_LATE_TOLERANCE` bound ngoài `15..30`), `timezone != Asia/Ho_Chi_Minh`, hoặc duration âm → **`400`**.<br>• `PUT /draft/{id}` (alias `/drafts/{id}`) với `If-Match` / `expectedUpdatedAt` đúng → **`200 OK`**; dùng lại `expectedUpdatedAt` cũ → **`409 RESOURCE_VERSION_CONFLICT`**.<br>• `POST /revisions/{id}/activate` (không truyền `effectiveFrom`) → **`200 OK`**, trạng thái chuyển sang **`CURRENT`**, bản `CURRENT` trước đó được đóng `effectiveUntil` và chuyển thành **`SUPERSEDED`**.<br>• `GET /effective` (Platform scope & Site scope) trả đúng nguồn `PLATFORM_DEFAULT` / `SITE_OVERRIDE`. *(Nếu Site override vượt bounds đã duyệt, hệ thống fail-closed trả **`503 RESERVATION_POLICY_UNAVAILABLE`** theo Design v1.6.)* |
| **02 - Payment Admin Deferred Lock (`P1-R1`)** | `2` | • `GET /api/v1/admin/integrations/payment` (với Admin token) → **`404 Not Found`**, response body **rỗng (`0 bytes`)**, không có header `Content-Type` JSON.<br>• `PUT /api/v1/admin/integrations/payment` (với Admin token + payload `{}`) → **`404 Not Found`**, response body **rỗng (`0 bytes`)**, không có `Content-Type`. *(Đã fix `SPARK-414`)* |
| **03 - Notification Integration** | `1` | • `GET /api/v1/admin/integrations/notifications` (với Admin token) → **`200 OK`**, trả mảng `channels` gồm đúng 4 phần tử theo thứ tự: **`EMAIL`**, **`SMS`**, **`PUSH`**, **`IN_APP`**, tương ứng với `LOCAL_EMAIL_CAPTURE_FIXTURE`, `LOCAL_SMS_FIXTURE`, `LOCAL_PUSH_FIXTURE`, `IN_APP_FIXTURE`, tất cả `status = "ACTIVE"` và `isReady = true`. |
| **04 - Immutable Operational Policy Snapshot** | `10` | Kiểm tra tính bất biến của policy snapshot gắn với booking/quote trước và sau khi Admin kích hoạt một bản Platform Policy mới.<br>*(**Lưu ý dependency `U19 / SPARK-273`:** Route `/api/reservation-terms` cũ trả `404`; route hiện hành `/api/reservation-quotes` trên `develop` trả `503 RESERVATION_ADMISSION_DISABLED` khi môi trường chưa bật `ReservationAdmission:Enabled=true` + RSA S2S keys của `SPARK-273`. Nếu môi trường QA chưa bật luồng này, Folder 04 được ghi nhận **`BLOCKED`** — không phải PASS/FAIL của `SPARK-340`.)* |
| **05 - Scheduling & Write RBAC** | `11` | • Tạo bản `DRAFT` (`POST /draft`) và gọi `POST /revisions/{id}/activate` với `effectiveFrom` ở tương lai → **`200 OK`**, trạng thái **`SCHEDULED`**.<br>• `GET /revisions?status=SCHEDULED` liệt kê đúng bản vừa hẹn lịch.<br>• Tạo bản `DRAFT` thứ 2 và kích hoạt trùng vào đúng `effectiveFrom` tương lai đó → Bị từ chối với **`409 OVERLAPPING_POLICY_INTERVAL`**.<br>• Owner và Driver gọi `POST /draft`, `PUT /draft/{id}`, `POST /revisions/{id}/activate` → Tất cả đều bị chặn với **`403 Forbidden`**. |

### 4.3 Dọn dẹp các bản `SCHEDULED` tương lai sau khi chạy xong Postman / Newman
Vì Folder 05 trong Postman tạo ra một bản Platform Policy hẹn lịch tương lai (`SCHEDULED`), bản `CURRENT` hiện tại sẽ bị gán `effective_until = <thời điểm tương lai>`. Để đưa `operations-db` về trạng thái sạch ban đầu sau khi chạy Newman xong, chạy câu SQL sau trên `operations-db`:

```powershell
docker exec smartpark-schema-operations-db-1 psql -U smartpark_operations -d smartpark_operations -c "
BEGIN;
DELETE FROM operational_policies
WHERE tenant_id IS NULL AND site_id IS NULL AND is_active = true AND effective_from > now();
UPDATE operational_policies
SET effective_until = NULL
WHERE id = (
    SELECT id FROM operational_policies
    WHERE tenant_id IS NULL AND site_id IS NULL AND is_active = true AND effective_from <= now()
    ORDER BY version DESC LIMIT 1
);
COMMIT;"
```

---

## 5. Kiểm thử trực tiếp Endpoint mới `EX-06` (`GET /api/v1/admin/facility-directory`)

Đây là endpoint mới trên `FacilityService` (`http://localhost:5045`) phục vụ dropdown chọn Tên Tenant & Parking Site ở tab **Effective Policy**:

```powershell
# 1. Không gửi token -> Bắt buộc trả 401
curl.exe -i "http://localhost:5045/api/v1/admin/facility-directory"

# 2. Gửi token của Owner hoặc Driver -> Bắt buộc trả 403
curl.exe -i -H "Authorization: Bearer $ownerToken" "http://localhost:5045/api/v1/admin/facility-directory"

# 3. Gửi token của Admin -> Bắt buộc trả 200 kèm danh sách tenants[] và sites[]
Invoke-RestMethod -Uri "http://localhost:5045/api/v1/admin/facility-directory" `
    -Headers @{ Authorization = "Bearer $adminToken" } | ConvertTo-Json -Depth 5
```

**Checklist kiểm chứng response của `GET /api/v1/admin/facility-directory`:**
- [ ] `success = true`, `data.tenants` và `data.sites` là mảng được sắp xếp theo bảng chữ cái `name` rồi đến `code`.
- [ ] Mỗi phần tử trong `tenants` gồm `{ id, name, code, status }` — **không lộ** `contactEmail` hay `contactPhone`.
- [ ] Mỗi phần tử trong `sites` gồm `{ id, tenantId, name, code, status, isActive }` — các site/tenant đã xóa mềm (`deleted_at IS NOT NULL`) không xuất hiện.

---

## 6. Kiểm thử Giao diện FE + BE Localhost (`http://localhost:5173`)

Đăng nhập vào `http://localhost:5173` bằng tài khoản **Admin** (`admin@smartpark.local`), sau đó vào menu bên trái: **System Configuration**.

### 6.1 Tab 1: `Operational Policies`
- [ ] **Hiển thị Catalogue & Active Baseline:**
  - Hiển thị thẻ `Platform Policy Catalogue` kèm badge version (`v1`, `v2`...), `Effective from`, và `Timezone Asia/Ho_Chi_Minh`.
  - Hiển thị đầy đủ **14 tham số** chia theo nhóm rõ ràng: **10 tham số** gắn badge `Overridable by site` và **4 tham số chống lạm dụng** (`RAPID_CANCELLATION_*`, `DAILY_CANCELLATION_LIMIT`) gắn badge `Platform only`, kèm `Platform default` và `Site range` (nếu đã cấu hình bound).
- [ ] **Tạo & Chỉnh sửa Draft:**
  - Bấm **Create draft** → Mở modal `Create policy draft`, bấm **Create draft** trong modal → Tạo thành công bản `DRAFT` mới; bảng **Policy Revisions** bên dưới xuất hiện bản `DRAFT` vừa tạo.
  - Trên dòng `DRAFT`, bấm **Edit draft** → Sửa một giá trị hợp lệ (ví dụ đổi `Payment hold duration` từ `5` lên `10` phút) rồi bấm **Save draft** → Lưu thành công, cột `Updated` được cập nhật.
- [ ] **Quy tắc Validation `Override Bounds` (Design v1.6):**
  - Mục `Owner override bounds` trong modal chỉ hiển thị đúng **10 tham số cho phép ghi đè** (4 tham số Platform-only không có mục nhập bound).
  - *Lưu ý thiết kế (`D01`):* `overrideBounds` là khung giới hạn áp cho **Owner Site Override**, **không** bắt buộc `Platform Default` phải nằm bên trong `[Minimum, Maximum]` của Owner override (ví dụ Platform default = `20` với bound `25–60` vẫn hợp lệ và lưu được theo Design v1.6).
  - Các lỗi bắt buộc bị chặn:
    - Nhập `Minimum > Maximum` → Báo lỗi *"Bound maximum must be greater than or equal to the minimum."*
    - Nhập `RESERVATION_MIN_DURATION > RESERVATION_MAX_DURATION` (quy đổi cùng phút) → Báo lỗi *"Maximum reservation duration must be at least the minimum duration."*
    - Nhập `ARRIVAL_LATE_TOLERANCE` (hoặc bound của nó) ngoài khoảng `15..30` phút → Báo lỗi *"Arrival late tolerance must be between 15 and 30 minutes."*
    - Nhập số thập phân hoặc số âm ở giá trị dương → Báo lỗi số nguyên hợp lệ / `> 0`.
- [ ] **Kiểm tra Optimistic Concurrency (Chống ghi đè giữa 2 tab trình duyệt):**
  - Mở cùng modal **Edit draft** của 1 bản `DRAFT` ở **Tab trình duyệt A** và **Tab trình duyệt B**.
  - Ở **Tab A**: Đổi một giá trị và bấm **Save draft** → Thành công.
  - Ở **Tab B** (chưa tải lại): Đổi một giá trị khác và bấm **Save draft** → Hệ thống trả **`409 RESOURCE_VERSION_CONFLICT`**, UI hiển thị cảnh báo *"This draft was changed by another administrator. Reload the latest state and try again."*, không ghi đè mất dữ liệu của Tab A.
- [ ] **Kích hoạt Ngay (`Activate now`) & Hẹn lịch (`Schedule activation`):**
  - Để trống ô `Activate from (optional)`, bấm **Activate** trên dòng `DRAFT` và xác nhận **Activate now** → Bản nháp chuyển thành **`CURRENT`**, bản `CURRENT` cũ chuyển thành **`SUPERSEDED`**.
  - Tạo thêm 1 bản `DRAFT`, chọn `Activate from (optional)` ở tương lai, bấm **Activate** và xác nhận **Schedule activation** → Bản nháp chuyển thành **`SCHEDULED`**.
  - Các dòng không phải `DRAFT` (`CURRENT`, `SCHEDULED`, `SUPERSEDED`) là **chỉ đọc (Read-only)** trên bảng lịch sử (cột `Actions` hiển thị `—`). Nếu cần xem chi tiết JSON snapshot của một revision đã publish, kiểm tra qua API `GET /api/v1/admin/policies/operations/revisions/{id}`.
- [ ] **Bộ lọc Revision History:**
  - Lọc theo `Status` (`ALL`, `DRAFT`, `SCHEDULED`, `CURRENT`, `SUPERSEDED`) và `Scope` (`ALL`, `PLATFORM`) cập nhật danh sách và phân trang (`Previous` / `Next`) chính xác.

### 6.2 Tab 2: `Effective Policy` (Mô phỏng chính sách & Dropdown Tên Tenant/Site `EX-06`)
- [ ] **Mô phỏng cấp Platform (Mặc định):**
  - Khi mới mở tab (hoặc khi để `Tenant = Platform scope (all tenants)` và `Parking site = Platform scope (no site)`), bấm **Evaluate** → Hiển thị bảng 14 tham số hiệu lực với badge nguồn **`Platform default`** và thông tin version Platform đang áp dụng (`Platform revision v...`).
- [ ] **Kiểm tra Dropdown Tên + Mã Code (`EX-06`):**
  - Mở dropdown **Tenant (optional)** → Hiển thị danh sách tên thật kèm mã trong ngoặc, ví dụ: `SmartPark Demo Owner (DEMO-OWNER)`. **Không** hiển thị chuỗi UUID thô làm nhãn.
  - Mở dropdown **Parking site (optional)** → Hiển thị danh sách tên bãi xe kèm mã trong ngoặc, ví dụ: `SmartPark Demo HQ (DEMO-HQ)` (nếu site nào inactive sẽ có hậu tố ` [INACTIVE]`).
- [ ] **Tương tác lọc chéo giữa Tenant và Parking Site:**
  - **Chọn Tenant trước:** Chọn 1 Tenant có bãi xe → Dropdown `Parking site` tự động lọc chỉ còn các bãi xe thuộc đúng Tenant đó, đồng thời hiện dòng nhắc *"Select a parking site for this tenant, or reset to platform."* và nút **Evaluate** bị disable cho tới khi chọn Site.
  - **Chọn Parking Site trước:** Bấm **Reset to platform**, sau đó chọn thẳng 1 `Parking site` → Ô `Tenant` tự động nhảy sang đúng Tenant sở hữu bãi xe đó.
  - **Đổi sang Tenant khác:** Khi đang chọn Site A của Tenant 1, đổi ô `Tenant` sang Tenant 2 → Ô `Parking site` tự động xóa chọn Site A (về rỗng).
  - **Tenant chưa có Site nào (`D05`):** Nếu chọn 1 Tenant chưa có bãi xe nào → Hiển thị đúng dòng thông báo *"No parking sites are available for the selected tenant. Choose another tenant or reset to platform."* và nút **Evaluate** bị **disabled**.
  - **Nút `Reset to platform`:** Bấm **Reset to platform** → Cả 2 dropdown `Tenant` và `Parking site` về lại rỗng (`Platform scope`) và bảng kết quả hiển thị lại chính sách cấp Platform.
- [ ] **Mô phỏng cấp Site (Site đã có Policy vs Site chưa có Policy vs Site vượt Bounds):**
  - Chọn `SmartPark Demo Owner` + `SmartPark Demo HQ` (đã seed site policy) rồi bấm **Evaluate** → Hiển thị đầy đủ 14 tham số, phân biệt rõ tham số nào kế thừa từ Platform (`Platform default`) và tham số nào do bãi xe ghi đè (`Site override`).
  - Chọn một Site mới tạo chưa được Owner publish bản policy đầu tiên rồi bấm **Evaluate** → Hiển thị banner lỗi rõ ràng kèm nút **Retry**: *"This site has no active policy revision at that time. The lot owner must publish an initial revision to establish an effective policy."*
  - *(Nếu thử trường hợp bất thường: Site policy có giá trị ghi đè nằm ngoài Platform Bounds vừa kích hoạt, resolver fail-closed và API trả **`503 RESERVATION_POLICY_UNAVAILABLE`** theo Design v1.6 — tuyệt đối không tự clamp.)*
- [ ] **Mô phỏng theo thời điểm (`Evaluate at`):**
  - Chọn một thời điểm `Evaluate at` trong quá khứ hoặc tương lai (ví dụ thời điểm sau khi một bản `SCHEDULED` có hiệu lực) rồi bấm **Evaluate** → Kết quả phản ánh đúng bản policy có hiệu lực tại thời điểm được chọn.

### 6.3 Tab 3: `Integrations` (PayOS MVP Lock `P1-R1` & Notification Channels)
- [ ] **Khu vực Payment Gateway (`PayOS`) — Khóa tĩnh `Deferred`:**
  - Hiển thị card tĩnh:
    - Tiêu đề: **`Payment configuration deferred`**
    - Nội dung: **`PayOS configuration is unavailable in this MVP.`**
  - **Không** có bất kỳ ô input `Mode`, `Base URL`, `Client ID`, `API Key`, `Checksum Key` hay nút `Save` nào trên giao diện.
  - Mở `DevTools (F12) → Network`: Chuyển qua lại giữa các tab **Operational Policies** ↔ **Effective Policy** ↔ **Integrations** hoặc bấm F5 tải lại trang → Xác nhận có **0 request** gọi tới `/api/v1/admin/integrations/payment`.
- [ ] **Khu vực Notification Channels — Read-Only Inspection:**
  - Hiển thị đúng **4 thẻ kênh thông báo** theo thứ tự cố định: **`EMAIL`**, **`SMS`**, **`PUSH`**, **`IN-APP`**.
  - Mỗi thẻ hiển thị rõ: tên kênh, badge trạng thái (`ACTIVE`), badge sẵn sàng (`Ready`), `Provider: ...`, mô tả kênh và `Last tested`.
  - Khi tải dữ liệu thành công, không có nút Refresh riêng (UI là read-only inspection tại thời điểm mở tab; chỉ khi API lỗi mới hiển thị nút **`Retry`** để tải lại).

---

## 7. Kiểm tra Hồi quy sau khi Merge `develop` (Regression Check)

Do nhánh `SPARK-340` đã merge toàn bộ các tính năng mới nhất từ `develop` (`SPARK-267`, `SPARK-269`, `SPARK-273`, `SPARK-331`, `SPARK-338`, PR `#117` Demo PayOS Bypass, PR `#118` Owner Policy UI), kiểm tra nhanh 2 luồng sau để xác nhận tích hợp:

- [ ] **R1 — Owner Operational Policy UI (`Owner → Policies`):**
  - Đăng nhập bằng `Owner` (`owner@smartpark.local`), vào mục **Policies**, chọn bãi xe → Xem được khung giới hạn `Platform Bounds` do Admin cấu hình ở `SPARK-340`, lưu bản nháp và publish chính sách cấp bãi xe bình thường.
- [ ] **R2 — Driver / Operator Demo PayOS Payment Bypass (`POST /api/v1/payments/orders/{orderId}/demo-pay`):**
  - *(Yêu cầu môi trường local/QA bật `SMARTPARK_PAYOS_ENABLE_DEMO_BYPASS=true` nếu đang chạy không phải `Development`)*: Thực hiện Demo PayOS Bypass → `PayOsWebhookSimulatorAdapter` tự động gắn binding key vào `ICheckoutSigningBindings` và xác thực chữ ký webhook qua `PayOsAdapter.VerifyAndParseWebhookAsync` thành công (`200 OK`, `status = "SUCCESS"`, đơn hàng chuyển sang `PAID`).

---

## 8. Bảng ghi nhận kết quả QA Sign-Off

| # | Hạng mục kiểm thử | Trạng thái (`PASS` / `FAIL` / `BLOCKED` / `NOT RUN`) | Ghi chú / Mã lỗi (nếu có) |
|---|---|---|---|
| 1 | **Automated Backend Tests** (`PaymentService`, `OperationService`, `NotificationAuditService`, `FacilityService`) | | |
| 2 | **Real PostgreSQL Concurrency Tests** (`Payment`: 9/9, `Operation`: 3/3) | | |
| 3 | **Automated Frontend Tests** (`vite build` + 56 Node tests + 9 Vitest component tests) | | |
| 4 | **Postman / Newman Collection** (Folders `00`–`03`, `05` + `04` Booking Snapshot nếu bật `SPARK-273`) | | |
| 5 | **API `GET /api/v1/admin/facility-directory`** (`401` Anonymous, `403` Non-Admin, `200` Admin không lộ PII) | | |
| 6 | **UI Tab 1 — Operational Policies** (14-key Catalogue, 10 Overridable Bounds, Create/Edit/Validate Draft, `409` Concurrency, Immediate & Scheduled Activation) | | |
| 7 | **UI Tab 2 — Effective Policy Simulation** (Dropdown Tên + Mã Tenant/Site, lọc chéo tự động, Empty-tenant message, Evaluate Platform & Site scope) | | |
| 8 | **UI Tab 3 — Integrations** (PayOS static `Deferred` card + 0 network calls + API `404` rỗng `SPARK-414`; 4 Notification Channels read-only) | | |
| 9 | **Regression Check** (Owner Policy UI & Demo PayOS Payment Bypass) | | |
