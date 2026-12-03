# SPARK-237 Branch Verification — Test Guide Toàn Diện Cho Tester / QA

- **Jira:** `SPARK-237` — `[US-A01] Admin — Manage User and Account Access, Session Revocation and Audit`
- **Branch:** `feat/SPARK-237-admin-access-and-role-auth` (đã merge sạch mới nhất với `develop` tại `5934ea04`, 0 conflict)
- **Pull Request:** https://github.com/Quangthm/Mock-Project-Smart-Parking/pull/121 (`develop` ← `feat/SPARK-237-admin-access-and-role-auth`)
- **Đối tượng sử dụng:** QA / Tester kiểm thử từ Automated Tests → Database Migration → Postman API → FE + BE Localhost → SignalR Realtime → Central Audit & Outbox
- **Cập nhật:** 2026-11-30

> **Bảo mật:** Tài liệu này không chứa mật khẩu, JWT key hay connection string thật. Thay các placeholder `<local-...>` bằng giá trị trong môi trường local riêng của bạn.

---

## 1. Phạm vi chức năng chính cần kiểm thử (`SPARK-237`)

| Hạng mục | Nội dung cốt lõi đã triển khai |
|---|---|
| **A. Admin Directory & 6 hành động tường minh** | Xem danh sách Users + từng Account con (`accounts[]`, `isProtectedAdmin`, `isAdminLocked`, `isAdminDisabled`, `loginActivity[].accountId`). Hỗ trợ đúng **6 action tường minh**: `LOCK_USER`, `UNLOCK_USER`, `DISABLE_USER`, `RE_ENABLE_USER`, `DISABLE_ACCOUNT`, `RE_ENABLE_ACCOUNT`. Bắt buộc có `reason`; hỗ trợ `Idempotency-Key`; chặn tự khóa chính mình & bảo vệ **sole seeded Admin** (`409 ADMIN_ACCOUNT_PROTECTED`); `admin_*` tách biệt hoàn toàn với `users.status` / `accounts.status`. |
| **B. Thu hồi phiên & SignalR Realtime (`/hubs/access`)** | Lock/Disable User thu hồi toàn bộ phiên của User; Disable Account chỉ thu hồi phiên của đúng Account đó (Account anh em giữ nguyên). Gửi sự kiện `AccessRevoked` (`USER_LOCKED`, `USER_DISABLED`, `ACCOUNT_DISABLED`) qua SignalR `/hubs/access` tới đúng connection bị ảnh hưởng; FE tự đá về màn hình Sign In với thông báo an toàn mà **không gọi `POST /api/auth/logout`**. Unlock/Re-enable không khôi phục phiên cũ. |
| **C. Audit gốc & Central Audit Outbox** | Mọi mutation đều ghi vào `user_access_audit_events` + bảng `"OutboxMessage"` trong **cùng DB transaction** (không lộ password/token/secret), gửi `AuditProjectionEvent` sang `NotificationAuditService` qua MassTransit kèm `EventId` dedupe. |
| **D. Xóa bỏ hoàn toàn `permissions[]` & Hướng 1A** | Xóa vĩnh viễn `accounts.permissions` và `operator_grants.permissions` ở DB, Backend (`UserService`, `FacilityService`, `OperationService`, `PaymentService`) và FE. Tạo Operator từ chối field `permissions` (`400`); Operator & Owner ủy quyền bằng **role cố định** + **sở hữu tenant/site** (`GET /api/auth/owner-scope`, `GET /api/operators/site-scope`, `slot-scope`); backup slot qua `FacilityService` yêu cầu `reason`. |

**Các commit nền tảng trên nhánh:**
- `2afa5ba7` `feat(database): add admin access restriction columns, audit table, and drop retired permission arrays [SPARK-237]`
- `1fd0b88f` `refactor(auth): retire granular permission arrays and align owner/operator scope [SPARK-237]`
- `293b4e01` `feat(user): implement admin access restrictions, scoped revocation, SignalR hub, and audit outbox [SPARK-237]`
- `0479d4f5` `feat(frontend): add admin user/account restriction controls and live SignalR forced logout [SPARK-237]`
- `0c9afcc3` `test(user): add unit, Postgres, RabbitMQ, audit dedupe, and frontend tests for admin access [SPARK-237]`
- `d4eb301b` `docs(user): align canonical docs, Postman UAT assets, and completed session record [SPARK-237]`
- `1e76cc8c` `Merge remote-tracking branch 'origin/develop' into feat/SPARK-237-admin-access-and-role-auth`

---

## 2. Điều kiện tiên quyết & Thiết lập môi trường

### 2.1 Migration Database (`UserDb`) — **BẮT BUỘC cho DB đã tạo trước đó**
> Với DB tạo mới hoàn toàn từ `scripts/database/microservices/01-user-access-service-db.sql`, schema đã bao gồm sẵn các thay đổi của `SPARK-237`. Với DB đang chạy từ trước, **phải backup trước khi migrate** vì bước xóa `accounts.permissions` và `operator_grants.permissions` không thể hoàn tác.

1. Backup `UserDb`:
   ```powershell
   docker exec smartpark-schema-user-db-1 pg_dump -U smartpark_user -Fc smartpark_user > userdb_backup_before_spark237.dump
   ```
2. Chạy script migration:
   ```powershell
   Get-Content -Raw scripts/database/migrations/20261129_user_admin_access_and_drop_permissions.sql | docker exec -i smartpark-schema-user-db-1 psql -U smartpark_user -d smartpark_user -v ON_ERROR_STOP=1
   ```
3. Chạy script kiểm tra chỉ đọc (`BEGIN READ ONLY;`):
   ```powershell
   Get-Content -Raw scripts/database/test/verify-user-access-schema.sql | docker exec -i smartpark-schema-user-db-1 psql -U smartpark_user -d smartpark_user -v ON_ERROR_STOP=1
   ```
   - **Kết quả bắt buộc:** Dòng cuối cùng in ra `PASS: canonical User & Access schema, identity workflow, session binding and MassTransit outbox prerequisites verified; no changes made.`

*(Lưu ý khi dựng `smartpark-app` trên Docker: nếu `operation-service` báo lỗi thiếu bảng `qrtz_job_details`, nghĩa là volume `smartpark-schema_operations-schema-data` đã quá cũ — cần recreate container/volume `operations-db` từ `compose.schema-integration.yml`.)*

### 2.2 Cấu hình `.env` cho các chế độ test
Kiểm tra tệp `.env` ở thư mục gốc repository:
- **Khi test Postman (không nhập captcha Turnstile trên trình duyệt):** đặt tạm:
  ```env
  SMARTPARK_TURNSTILE_ENABLED=false
  ```
  *(Nhớ bật lại `true` sau khi xong Postman nếu cần test Turnstile bình thường.)*
- **Khi test Central Audit Outbox đẩy sang `notification-service` qua RabbitMQ:** bật cả 2 cờ (mặc định trong `compose.app.yml` đều là `false`):
  ```env
  SMARTPARK_MESSAGING_ENABLED=true
  Messaging__OutboxDeliveryEnabled=true
  ```

### 2.3 Khởi động stack Docker & Seed dữ liệu
```powershell
# Khởi động các DB tích hợp (nếu chưa chạy)
docker compose --project-name smartpark-schema --env-file .env -f compose.schema-integration.yml up -d

# Build & chạy toàn bộ ứng dụng BE + FE
.\scripts\run-app-service.ps1 -Service All

# Seed dữ liệu demo (nếu chưa seed)
.\scripts\seed-demo-site.ps1
```

**Cổng dịch vụ local:**
- `UserService`: `http://localhost:5035` (`GET /health`)
- `FacilityService`: `http://localhost:5045` (`GET /health`)
- `OperationService`: `http://localhost:5055`
- `PaymentService`: `http://localhost:5065`
- `NotificationAuditService`: `http://localhost:5068` (`GET /health`)
- `Frontend`: `http://localhost:5173`

### 2.4 Lấy ID thật trong DB để điền vào Postman Environment
- **Lấy `seededAdminUserId`, `driverAUserId`, email các role từ `UserDb`:**
  ```powershell
  docker exec smartpark-schema-user-db-1 psql -U smartpark_user -d smartpark_user -c "
  SELECT u.id AS user_id, u.email, u.status, a.id AS account_id, a.role_code, a.tenant_id, a.site_id
  FROM users u
  LEFT JOIN accounts a ON a.user_id = u.id AND a.deleted_at IS NULL
  WHERE u.deleted_at IS NULL
  ORDER BY u.email, a.role_code;"
  ```
- **Lấy `siteId`, `lotId`, `slotId` từ `FacilityDb`** *(trong `FacilityService`, route `/api/parking-lots/{id}/slots/{slot}/backup` dùng cùng ID của `parking_sites.id`, nên `siteId` = `lotId` = `site_and_lot_id`)*:
  ```powershell
  docker exec facility-db-1 psql -U smartpark_facility -d smartpark_facility -c "
  SELECT ps.id AS site_and_lot_id, ps.site_code, s.id AS slot_id, s.slot_code, s.physical_state, s.reservation_state
  FROM parking_slots s
  JOIN parking_sites ps ON ps.id = s.site_id
  WHERE s.deleted_at IS NULL AND ps.deleted_at IS NULL
  ORDER BY ps.site_code, s.slot_code
  LIMIT 10;"
  ```

---

## 3. Kiểm thử tự động (Automated Verification)

Chạy tuần tự các bộ kiểm thử sau từ thư mục gốc (lưu ý **không chạy `-Mode Postgres` và `-Mode PostgresRabbitMQ` song song** để tránh contention trên container PostgreSQL test):

| # | Lệnh thực thi | Kết quả kỳ vọng |
|---|---|---|
| **A1** | `dotnet build SmartParking.slnx -c Release --nologo` | `Build succeeded`, **0 errors** |
| **A2** | `dotnet test tests/Services/SmartParking.UserService.Tests/SmartParking.UserService.Tests.csproj -c Release --no-build --nologo --filter "Category!=Postgres&Category!=PostgresRabbitMQ"` | **PASS — 443/443** (`0 failed, 0 skipped`) |
| **A3** | `dotnet test tests/Services/SmartParking.NotificationAuditService.Tests/SmartParking.NotificationAuditService.Tests.csproj -c Release --no-build --nologo` | **PASS — 255/255** (`0 failed, 0 skipped`) |
| **A4** | `dotnet test scripts/architecture/SmartParking.Architecture.Tests/SmartParking.Architecture.Tests.csproj -c Release --no-build --nologo --filter "Category=Architecture"` | **PASS — 12/12** (`0 failed, 0 skipped`) |
| **A5** | `.\scripts\test-backend.ps1 -Mode Postgres -NoBuild` *(cần `compose.tests.yml` & `smartpark.local.runsettings`)* | **`Postgres verified: 95 tests, no failures or skips`** (`68 UserService + 27 FacilityService`) |
| **A6** | `.\scripts\test-backend.ps1 -Mode PostgresRabbitMQ -NoBuild` *(cần test Postgres + RabbitMQ)* | **`PostgresRabbitMQ verified: 2 tests, no failures or skips`** |
| **A7** | `npm --prefix FE run build` | `✓ built`, exit code `0` |
| **A8** | `node --test tests/frontend/*.test.cjs` | **PASS — 362/362** (`0 failed`) |

> **Lưu ý về `.\scripts\test-backend.ps1 -Mode Offline`:** Lệnh này chạy toàn solution (`2,064/2,064` test thực thi **PASS, 0 failed**), nhưng script `test-backend.ps1` throw ở bước kiểm tra cuối do có **56 test tích hợp DB có sẵn từ trước** ở `OperationService`/`PaymentService`/`FacilityService`/`UserService` chưa gắn `[Trait("Category", "Postgres")]` (ngoài phạm vi `SPARK-237`).

---

## 4. Kiểm thử API bằng Postman (Folders 01 → 06, 46 requests)

### 4.1 Import & Thiết lập
1. Import **Collection:** `docs/04-testing/postman/SPARK-237-Admin-Access-and-Role-Auth.postman_collection.json`
2. Import **Environment:** `docs/04-testing/postman/SPARK-237-Local.postman_environment.example.json` → Duplicate thành `SPARK-237 - Local (Private)` và chọn làm Environment hiện tại.
3. Điền đầy đủ tài khoản local + `seededAdminUserId`, `driverAUserId`, `targetUserSearch`, `siteId`, `lotId`, `slotId` (lấy ở Mục 2.4).
4. **Kiểm tra 2 biến đặc biệt:**
   - **`idempotencyKey`:** Mặc định đã tắt (`enabled: false`) — **giữ nguyên trạng thái bỏ tick** để pre-request script ở Folder 04 tự sinh key không bị giá trị rỗng ở Environment ghi đè.
   - **`newOperatorEmail`:** Mỗi lần chạy lại Folder 06 lần thứ 2 trở đi, đổi thành email mới để tránh `409 EMAIL_EXISTS`.
   - **`multiAccountAccessToken`** *(tùy chọn)*: Chỉ phục vụ 1 request `"Sibling account unaffected by account disable"` ở Folder 05 (dán `accessToken` của Account thứ 2 thuộc cùng 1 user). Nếu chưa chuẩn bị multi-account, có thể bỏ tick riêng request đó khi chạy Folder 05 (logic này đã được `UserManagementTests` kiểm chứng trực tiếp trên Postgres thật).

### 4.2 Ma trận kiểm tra theo Folder

| Folder | Các case bắt buộc phải PASS |
|---|---|
| **01 - Auth & Baseline Logins** | 5 login (Admin, Owner, Operator, Driver A, Driver B) + `GET /api/auth/me` trả `200`, lưu `adminUserId` (`userId \|\| id`). |
| **02 - Admin Directory & Expanded Account View** | `GET /api/users` phân trang đúng; `status=disabled` chỉ trả các user/account bị admin disable; `search` + `role=driver` trả đúng user và bắt `targetUserId`/`targetAccountId`; `GET /api/users/{id}` có `accounts[]`, `isAdminLocked`, `isAdminDisabled`, `isProtectedAdmin`, `loginActivity[].accountId` và **không lộ** hash/token/secret; ID không tồn tại trả `404 USER_NOT_FOUND`. |
| **03 - Input Validation & Sole Admin Protection** | Body cũ `{"status":"locked"}` → `400`; thiếu/rỗng `reason` → `400 VALIDATION_FAILED`; action lạ `SUSPEND_USER` → `400`; `Idempotency-Key` header ≠ body → `400`; PATCH chính mình & PATCH `seededAdminUserId` → `409 ADMIN_ACCOUNT_PROTECTED`; Driver gọi directory → `403`. Xác nhận trạng thái target không bị thay đổi. |
| **04 - 6 Explicit Actions, Independence & Idempotency** | Chạy **đúng thứ tự**: `LOCK_USER` (`200`, `status: "locked"`) → lặp `LOCK_USER` (`409 INVALID_STATUS_TRANSITION`) → `UNLOCK_USER` (`200`, `status: "active"`) → replay cùng `Idempotency-Key` + cùng payload (`200`, **không sinh thêm dòng audit**) → cùng `Idempotency-Key` nhưng khác `reason` (`409 IDEMPOTENCY_CONFLICT`) → `DISABLE_USER` (`200`, `isAdminDisabled: true`, kiểm tra `isAdminLocked: false` & mọi `accounts[].isAdminDisabled: false`) → `RE_ENABLE_USER` (`200`) → `DISABLE_ACCOUNT` (`200`, target account giữ `account.status: "active"` & `isAdminDisabled: true`, User vẫn `"active"`) → `RE_ENABLE_ACCOUNT` (`200`). |
| **05 - Scoped Session Revocation & Refresh Serialization** | Bắt đầu bằng `Login - Driver A (fresh session)` → refresh baseline (`200`, rotated token mới khác token cũ) → Admin lock Driver A (`200`) → token cũ của Driver A gọi API (`401`) → refresh bằng token vừa xoay (`401`) → login lại khi bị lock (`401`/`403`, không có `accessToken`) → refresh serialization trên Driver B: xoay lần 1 (`200`), replay token cũ trước xoay (`401`) → kết thúc bằng `Admin unlocks Driver A (cleanup)` (`200`, khôi phục Driver A). |
| **06 - Retired Permission Arrays & Huong 1A** | `POST /api/users` có `"permissions": [...]` → **`400`**; `POST /api/users` chỉ với `{ fullName, email, siteIds }` → `201` không chứa `permissions`; `GET /api/operators/site-scope?siteId=...` & `slot-scope?siteId=...` → `200` dạng unwrapped `{ userId, tenantIds }`; Operator gọi backup slot kèm `reason` trên `FacilityService` (`200`/`201`/`204`), thiếu/rỗng `reason` → **`400`**; chi tiết `ManagedUser` không có key `"permissions"` và mọi account có `roleCode`. |

---

## 5. Kiểm thử giao diện FE + BE & SignalR Realtime (`http://localhost:5173`)

Mở **2 cửa sổ trình duyệt độc lập**:
- **Cửa sổ 1:** Đăng nhập **Admin**.
- **Cửa sổ 2 (Incognito):** Dùng lần lượt cho **Driver A**, **Owner**, **Operator**.

### 5.1 Màn hình Admin — Users Management
- [ ] Bộ lọc trạng thái có tùy chọn **`disabled`**; tìm kiếm hoạt động đúng.
- [ ] Mở chi tiết **Admin** (`seededAdmin`): hiển thị trạng thái được bảo vệ (`Protected`), **toàn bộ 4 nút khóa/mở/vô hiệu hóa đều bị disable**.
- [ ] Mở chi tiết **Driver A**: thấy phần **Accounts** riêng biệt cùng nút `Disable Account` / `Re-enable Account`; 4 nút mức User ghi rõ `Lock User`, `Unlock User`, `Disable User`, `Re-enable User`.
- [ ] Để trống ô **Reason** và bấm action → UI chặn, bắt buộc nhập lý do.
- [ ] **Kiểm tra reset `reason`:** Gõ thử chuỗi vào ô `Reason` khi đang chọn user X (chưa submit), click chuyển sang user Y → ô `Reason` tự reset về rỗng (`""`).

### 5.2 SignalR Live Forced Logout (`/hubs/access`) — **BẮT BUỘC**
Trên **Cửa sổ 2 (Driver A)**, mở `DevTools (F12) → Network`, bật **Preserve log**, lọc `hubs/access` (WebSocket đang ở trạng thái `101`) và `api/auth/logout`:
- [ ] **Scenario 1 (`LOCK_USER` → `USER_LOCKED`):** Admin bấm **Lock User** với Driver A → Cửa sổ 2 nhận frame `AccessRevoked` (`reasonCode: "USER_LOCKED"`, `scope: "USER"`), **tự chuyển về Sign In kèm thông báo tài khoản bị khóa**, và tab Network có **0 request tới `POST /api/auth/logout`**. Đăng nhập lại bị chặn cho đến khi Admin **Unlock User**.
- [ ] **Scenario 2 (`DISABLE_USER` → `USER_DISABLED`):** Admin bấm **Disable User** → Cửa sổ 2 nhận `USER_DISABLED`, đá về Sign In với thông báo bị vô hiệu hóa, **0 request `/api/auth/logout`**. Mở lại bằng **Re-enable User**.
- [ ] **Scenario 3 (`DISABLE_ACCOUNT` → `ACCOUNT_DISABLED`, nếu test multi-account):** Đăng nhập 2 account của cùng 1 user ở 2 profile trình duyệt khác nhau. Admin bấm **Disable Account** trên Account 1 → chỉ phiên Account 1 nhận `ACCOUNT_DISABLED` và bị đá về Sign In (**0 `/api/auth/logout`**); phiên Account 2 vẫn hoạt động bình thường.
- [ ] **Scenario 4 (Fallback khi rớt WebSocket):** Cho Cửa sổ 2 **Offline** tạm trên DevTools → Admin **Lock User** → bật lại Online và tải trang/gọi API bảo vệ → nhận `401` và tự đá về Sign In.
- [ ] **Scenario 5 (Unlock/Re-enable không hồi sinh phiên cũ):** Thử dùng lại `accessToken` hoặc `refreshToken` đã lưu trước khi bị khóa sau khi Admin đã Unlock → vẫn bị từ chối `401`.

### 5.3 Màn hình Owner & Operator (Bỏ `permissions` & Hướng 1A)
- [ ] **Owner → Create Operator:** Form chỉ có thông tin cơ bản + chọn bãi (`siteIds`), **không có danh sách checkbox `permissions`**. DevTools Network khi submit `POST /api/users` không gửi trường `permissions`.
- [ ] **Operator → Parking Lot → Slot Management:** **Không còn banner** `"Restricted Operator Permission / SLOT_OVERRIDE"`. Có thể đánh dấu backup / release slot kèm lý do (`200`/`201`/`204`).

---

## 6. Kiểm thử Database, Audit & Central Audit Outbox (Chỉ đọc)

Chạy sau khi hoàn tất Mục 4 và Mục 5:

```powershell
# 1. Xem log audit gốc vừa ghi trong UserDb (kiểm tra reason, scope, action, revoked_session_count)
docker exec smartpark-schema-user-db-1 psql -U smartpark_user -d smartpark_user -c "
SELECT event_id, actor_role, scope, action, reason, target_user_id, target_account_id, revoked_session_count, occurred_at
FROM user_access_audit_events
ORDER BY occurred_at DESC
LIMIT 15;"

# 2. Kiểm tra đối chiếu cặp cột admin_* trên bảng users
docker exec smartpark-schema-user-db-1 psql -U smartpark_user -d smartpark_user -c "
SELECT id, email, status, admin_locked_at, admin_locked_reason, admin_disabled_at, admin_disabled_reason
FROM users
WHERE deleted_at IS NULL
ORDER BY updated_at DESC
LIMIT 10;"

# 3. Kiểm tra không có bản ghi idempotency trùng (BẮT BUỘC trả về 0 rows)
docker exec smartpark-schema-user-db-1 psql -U smartpark_user -d smartpark_user -c "
SELECT actor_user_id, idempotency_key, count(*)
FROM user_access_audit_events
WHERE idempotency_key IS NOT NULL
GROUP BY actor_user_id, idempotency_key
HAVING count(*) > 1;"

# 4. Kiểm tra outbox trong UserDb (không chứa passwordHash/token/secret trong prior_state/resulting_state hay details)
docker exec smartpark-schema-user-db-1 psql -U smartpark_user -d smartpark_user -c "
SELECT \"MessageId\", \"MessageType\", \"SentTime\"
FROM \"OutboxMessage\"
ORDER BY \"SentTime\" DESC
LIMIT 15;"
```

Nếu đã bật 2 cờ RabbitMQ Outbox ở Mục 2.2, kiểm tra `NotificationDb`:
```powershell
docker exec smartpark-schema-notification-db-1 psql -U smartpark_notification -d smartpark_notification -c "
SELECT id, event_id, originating_service, action, resource_type, resource_id, occurred_at
FROM central_audit_projections
ORDER BY occurred_at DESC
LIMIT 15;"
```
- **Kỳ vọng:** `event_id` khớp với `user_access_audit_events.event_id`, `originating_service = 'UserService'`, và replay request cùng `Idempotency-Key` không tạo thêm bản ghi trùng (mỗi `event_id` chỉ có đúng 1 dòng).

---

## 7. Checklist Negative / Security & Giới hạn ngoài phạm vi

- [ ] Non-Admin gọi `/api/users/*` → `403`.
- [ ] Admin gửi payload cũ `{ "status": "locked" }` hoặc field `permissions` khi tạo Operator → bị từ chối cứng `400`.
- [ ] Legacy Operator chưa verify email nếu bị Admin unlock/re-enable không thể lách thành `ACTIVE` (quay về `PENDING_VERIFICATION`).
- [ ] Cross-tenant / Cross-site: Owner tenant A không thể tạo Operator hoặc thao tác trên site thuộc tenant B bị disable (`403`); Owner gọi route backup vận hành slot (`/api/parking-lots/{id}/slots/{slot}/backup`) bị từ chối `403` (chỉ assigned `SITE_OPERATOR`).

**Ngoài phạm vi `SPARK-237` (không log bug nếu không có):**
- Chỉnh sửa/tạo role mới hoặc màn hình cấu hình ma trận permission (đã loại bỏ hoàn toàn).
- Tạo thêm tài khoản Admin mới qua UI.
- Khôi phục mật khẩu/tài khoản (`UC-AUTH-06` đã hoãn sang ticket riêng).
- Tự động hủy booking/reservation hoặc hoàn tiền khi user bị khóa.

---

## 8. Bảng ghi nhận kết quả QA Sign-Off

| Hạng mục kiểm thử | Trạng thái (`PASS` / `FAIL` / `SKIPPED`) | Ghi chú / Mã lỗi (nếu có) |
|---|---|---|
| Migration DB + `verify-user-access-schema.sql` | | |
| Automated Backend (Build + Offline + Architecture + Postgres + RabbitMQ) | | |
| Automated Frontend (`vite build` + `tests/frontend`) | | |
| Postman Folders 01–06 (46 requests) | | |
| Browser Admin UI + Owner/Operator UI | | |
| Browser SignalR `/hubs/access` live forced-logout & 0 `/api/auth/logout` | | |
| SQL Audit (`user_access_audit_events`) & Central Audit Outbox dedupe | | |
