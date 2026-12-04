# User & Access Service — Database Documentation

> **Service**: User & Access Service (`UserDb`)  
> **Database file**: [`01-user-access-service-db.sql`](../../../../scripts/database/microservices/01-user-access-service-db.sql)  
> **Schema baseline**: Recorded v1.0 RC3 (Commit `6165024`, replacing v0.9), updated for the approved v1.1 one-role-per-Account clean-install model. This describes repository definitions, not an executed development database reset. Other v1.1 target gaps remain [DB25–DB27, DB30–DB33](../alignment-backlog.md#v11-schema-and-seed-alignment-pending).
> **Message Broker**: RabbitMQ + MassTransit  
> **Scope**: Quản lý định danh con người (`users`), tổ chức/doanh nghiệp (`tenants`), tài khoản theo ngữ cảnh (`accounts`), vai trò trực tiếp (`accounts.role_code` → `roles.code`), phương tiện (`vehicles`), vòng đời token xác thực (`user_refresh_tokens`), đăng ký OTP tài xế (`driver_registrations`), đơn đăng ký chủ bãi (`owner_applications`), phân công vận hành bãi (`operator_grants`), nhật ký thay đổi quyền truy cập của Admin (`user_access_audit_events`), xác thực nâng cao (`auth_challenges`, `workflow_deliveries`), MFA/TOTP (`mfa_credentials`), và persistence hạ tầng durable messaging của MassTransit (`"InboxState"`, `"OutboxState"`, `"OutboxMessage"`).

## v1.1 simulated identity target (DB26)

The [21 October V11-06 clarification](../../../05-project-management/decision-log/2026-10-21-vneid-simulation-guid.md) requires the fake VNeID API to return a GUID substitute and User & Access to persist the returned identifier linked to the user. This is a simulated user identifier, not a real government identity number, credential or authentication token. Mandatory consent/completion and the sole seeded Admin exemption remain unchanged. The concrete table/column/wire field, linkage constraints, retry consistency and retention mapping are design-pending under DB26/V11-DES-02. No existing column below is claimed to implement this new field direction, and no SQL/seed change is included. Acceptance: AC-113, NOT RUN.

## 0. Deployment profile

### SPARK-373 User image amendment — 7 November 2026

UserDb now owns `media_assets` and `media_holds`, plus nullable local FKs `users.avatar_asset_id` and `vehicles.image_asset_id`. Avatar ownership is User-scoped; vehicle ownership is the exact creator Driver Account and owned target/draft. The composite creator FK preserves User/Account ownership. Unique scoped upload keys and provider locators, concurrency versions, pending-work and retention indexes support reconciliation. Provider credentials and signed URLs are never stored in these rows.

Admission records immutable byte hash/type/size/dimensions, provider identity and policy timestamps. Unattached drafts expire after 24 hours; attached images after 30 days from admission. Holds retain independent origin, actor, reason/reference and acknowledgement/review/release metadata. Automatic deletion and operational hold-versus-delete integration remain [USER-MEDIA-CLEANUP-01](../../../05-project-management/decision-log/2026-11-06-user-media-cleanup-deferral.md); timestamps and expired-read checks are implemented now.

Fresh SQL includes the additive media schema. For initialized supported databases, `scripts/apply-workflow-migrations.ps1` performs the existing session/outbox preflight, applies the bounded media section of `microservices/01-user-access-service-db.sql` even when the old base is current, then runs `test/verify-user-media-schema.sql` alongside existing verification. The canonical media section is transactional and rerunnable; it does not reset volumes, auto-run at API startup, drop old columns or fetch/backfill URLs. Review [database rollout instructions](../../../../scripts/database/README.md#user-image-upgrade-and-rollback-spark-373).

`avatar_url`/`image_url` remain for reconciliation/rollback. Existing terms (`system_terms_and_conditions.document_url`), accepted `terms_id`, `lot_setup` and `draft_structure` are separate from uploaded applicant evidence. No terms or Partner-version table migration is included; DB25 stays deferred under the approved Partner PDF policy.

| Hạng mục | Giá trị |
|---|---|
| Database vật lý | `smartpark_user` (PostgreSQL 16, port `5441`) |
| Base DDL | [`01-user-access-service-db.sql`](../../../../scripts/database/microservices/01-user-access-service-db.sql) |
| Canonical UserDb layout | Base `01-user-access-service-db.sql` contains the runtime User, Account-bound session, replay-proof, MFA, Owner setup, and MassTransit inbox/outbox schema. Fresh setup applies this base and runs the read-only verifier. Existing/partial databases still require a separately reviewed migration rather than replay. |
| Deployment status | Base hiện tạo trực tiếp `accounts.role_code`; người vận hành thực hiện reset/recreate development DB sau khi review. Không có ALTER migration cho thay đổi role. SPARK-237 thêm cặp cột `admin_*` trên `users`/`accounts`, bảng `user_access_audit_events`, và xóa `accounts.permissions` + `operator_grants.permissions`; database đã khởi tạo cần migration thủ công đã review [`20261129_user_admin_access_and_drop_permissions.sql`](../../../../scripts/database/migrations/20261129_user_admin_access_and_drop_permissions.sql), không tự áp dụng |
| Runtime deviation | `roles` seed 7 mã thay vì 4 mã SRS; xem §5 |

---

## 1. Tổng quan kiến trúc

User & Access Service là **dịch vụ định danh, bảo mật và phân quyền trung tâm** của hệ thống SmartPark theo chuẩn kiến trúc v1.0 RC3. Service này quản lý cả danh tính người dùng cá nhân lẫn tổ chức pháp nhân (`tenants`). Toàn bộ các service khác (Facility, Operations, Payment, IoT, Notification) đều tham chiếu đến `user_id`, `account_id`, và `tenant_id` dưới dạng **Logical ID** — không có FK vật lý xuyên database.

```
Client → API Gateway (JWT RS256)
                 ↓
          User Service DB
          ┌───────────────┐
          │ users         │ ← Định danh con người
          │ accounts      │ ← Ngữ cảnh vận hành (tenant/site), role_code → roles.code
          │ roles         │ ← Danh mục vai trò
          │ vehicles      │ ← Phương tiện của driver
          │ user_refresh_tokens │ ← Token lifecycle
          │ driver_registrations│ ← OTP đăng ký
          │ owner_applications  │ ← Đơn chủ bãi
          │ operator_grants     │ ← Phân công vận hành (account/site)
          │ user_access_audit_events │ ← Audit thay đổi quyền của Admin
          │ "InboxState"        │ ← MassTransit inbox framework state
          │ "OutboxState"       │ ← MassTransit bus-outbox batch state
          │ "OutboxMessage"     │ ← Durable serialized messages chờ/đã relay
          └───────────────┘
```

**Nguyên tắc dữ liệu:**
- `users` = bản thể con người, tồn tại độc lập.
- `accounts` = bản thể vận hành, gắn với tenant/site, một `user` có thể có nhiều `account`; mỗi `account` có đúng một vai trò qua `role_code` bắt buộc.
- Tất cả cross-service references (đến Parking Service, Reservation Service…) sử dụng **Logical ID** lưu dưới dạng `UUID`, không enforce bằng FK vật lý.
- Ba bảng quoted-name `"InboxState"`, `"OutboxState"`, `"OutboxMessage"` là **framework persistence của MassTransit**, không phải business aggregate của User & Access. Application không đọc/ghi trực tiếp các bảng này để thực hiện nghiệp vụ; mapping được đăng ký bởi `AddTransactionalOutboxEntities()` và runtime outbox được cấu hình qua `AddEntityFrameworkOutbox<AppDbContext>()`.
- `OperatorAccessChanged` là integration event có `SchemaVersion` và `AggregateVersion`, được publish bằng scoped EF Bus Outbox. Consumer `smartpark-user-access-projection-v1` dùng EF inbox/deduplication rồi chỉ gửi SignalR invalidation hint; client phải tải lại trạng thái có thẩm quyền. Payload/access version không thay thế kiểm tra User, Account, Role và session hiện tại.
- `workflow_deliveries` là trạng thái delivery ở cấp ứng dụng cho workflow OTP/notification; nó **không thay thế** MassTransit transactional outbox tables và không nên được mô tả như cùng một storage concern.

---

## 2. Bảng `users` — Định danh con người

### 2.1 Mục đích nghiệp vụ

Lưu trữ **thông tin định danh vật lý của một con người** trong hệ thống. Đây là root entity của toàn bộ User Service — mọi `account`, `vehicle`, `refresh_token`, `driver_registration` và `owner_application` đều gắn vào một `user`. Bảng này giải quyết bài toán:
- Xác thực danh tính người dùng qua phone/email + password.
- Bảo vệ tài khoản khỏi brute-force bằng cơ chế lockout.
- Quản lý vòng đời tài khoản (ACTIVE → LOCKED → INACTIVE).
- Hỗ trợ soft-delete để giữ toàn vẹn dữ liệu lịch sử.

### 2.2 Traceability Mapping

| Mã yêu cầu | Loại | Nội dung liên quan |
|---|---|---|
| **FR-AUTH-01** | C | Đăng ký và xác minh OTP theo §3.1.1; giá trị xác thực bảo mật bị ràng buộc cứng |
| **FR-AUTH-02** | C | Xác thực theo §3.1.4, bao gồm logout, session/renewal termination, từ chối yêu cầu với account bị khóa |
| **FR-AUTH-03** | C | Driver chỉ được sửa `full_name`, `avatar_url` qua profile-edit thông thường; thay `email`/`phone` phải dùng re-verification flow riêng; role/status không customer-editable |
| **FR-AUTH-06** | C | Với mỗi protected operation: kiểm tra current role/permission, resource scope, **và** current account access state — token hợp lệ không đủ nếu account bị lock |
| **FR-AUTH-05** | C | Admin duyệt Owner registration sau khi có đủ company name, email, phone |
| **BR-AUTH-01–03** | — | Scoped roles; confirmed profile-edit/contact/password boundaries |
| **§3.1.1** | — | OTP valid 5 phút; sau 3 lần nhập sai → khóa 15 phút |
| **§3.1.4** | — | Access token 15 phút; refresh session tuyệt đối 7 ngày, inactivity 24 giờ; rotation không kéo dài tuyệt đối |
| **§4.3** | NFR | bcrypt cost factor 12; AES-256 at rest; JWT RS256; lockout 15 phút / 3 lần thất bại |
| **US-D08** | US | "Là Driver, tôi muốn đăng ký và đăng nhập vào hệ thống" |
| **US-A01** | US | "Là Admin, tôi muốn quản lý tài khoản người dùng" |

### 2.3 Bảng thuộc tính chi tiết

| Tên Cột | Kiểu & Ràng buộc | Ý nghĩa nghiệp vụ | Nguồn gốc dữ liệu / Cách sinh | Mapping SRS |
|---|---|---|---|---|
| `id` | `UUID PK DEFAULT uuid_generate_v4()` | Định danh duy nhất của con người trong hệ thống; được dùng làm Logical ID ở toàn bộ các service khác | Tự sinh bởi `uuid_generate_v4()` tại thời điểm INSERT | FR-AUTH-01 |
| `phone` | `VARCHAR(20) NULL` | Số điện thoại dùng để đăng nhập và nhận OTP qua SMS. `NULL` khi user đăng ký bằng email. | Do người dùng nhập khi đăng ký; format theo chuẩn Việt Nam | FR-AUTH-01; §3.1.1 |
| `email` | `VARCHAR(255) NULL` | Email dùng để đăng nhập và nhận OTP. `NULL` khi user đăng ký bằng số điện thoại. | Do người dùng nhập; Owner bắt buộc phải có email (§3.1.1) | FR-AUTH-01; FR-AUTH-05; §3.1.1 |
| `password_hash` | `VARCHAR(255) NOT NULL` | Giá trị băm của mật khẩu người dùng. **Không bao giờ lưu plain-text.** | Băm bằng **bcrypt** với cost factor 12 (§4.3) tại lớp Application trước khi INSERT | §4.3 (Security) |
| `full_name` | `VARCHAR(255) NOT NULL` | Tên hiển thị của người dùng; được phép sửa qua profile-edit flow thông thường | Do người dùng nhập khi đăng ký hoặc cập nhật; không cần re-verification | FR-AUTH-03 |
| `company_name` | `VARCHAR(255) NULL` | Tên công ty/doanh nghiệp, **bắt buộc với Owner** khi đăng ký; `NULL` với Driver và Operator | Do Owner nhập trong quá trình đăng ký. Admin kiểm tra trường này trước khi approve (FR-AUTH-05) | FR-AUTH-05; §3.1.1 |
| `avatar_url` | `TEXT NULL` | URL ảnh đại diện của người dùng; được phép sửa qua profile-edit flow thông thường | Legacy URL column; target is authorized User-owned upload/asset reference per media contract (DB18/DB25) | FR-AUTH-03 |
| `failed_login_attempts` | `INT NOT NULL DEFAULT 0` | Đếm số lần nhập sai thông tin đăng nhập **liên tiếp**. Khi đạt ngưỡng 3, tài khoản bị khóa tạm thời. Reset về 0 sau mỗi lần đăng nhập thành công | Tăng 1 mỗi khi authentication thất bại; reset khi thành công | FR-AUTH-02; §3.1.1; §4.3 (lockout 3 lần) |
| `locked_until` | `TIMESTAMPTZ NULL` | Thời điểm kết thúc khóa tạm thời do brute-force. `NULL` khi tài khoản không bị khóa tạm. Sau thời điểm này, tài khoản tự động cho phép đăng nhập lại mà không cần Admin can thiệp | Gán = `NOW() + INTERVAL '15 minutes'` tại lớp Application khi `failed_login_attempts` đạt ngưỡng (§4.3) | FR-AUTH-02; §3.1.1; §4.3 |
| `access_version` | `BIGINT NOT NULL DEFAULT 0` | Phiên bản access state dùng để phát hành sự kiện thay đổi quyền truy cập có thứ tự; không tự quyết định request authorization | Application increments it with the relevant access mutation | Access-event contract |
| `email_verified_at` | `TIMESTAMPTZ NULL` | Thời điểm email được xác thực thành công qua mã OTP | Application gán = `NOW()` khi xác thực thành công | FR-AUTH-03 |
| `phone_verified_at` | `TIMESTAMPTZ NULL` | Thời điểm số điện thoại được xác thực thành công qua mã OTP | Application gán = `NOW()` khi xác thực thành công | FR-AUTH-03 |
| `status` | `VARCHAR(50) NOT NULL DEFAULT 'ACTIVE'` | Trạng thái vòng đời của tài khoản người dùng. `PENDING_VERIFICATION`: Chờ xác thực OTP. `REJECTED`: Bị từ chối duyệt. Đây là trạng thái lifecycle; khóa/tắt bởi Admin được lưu riêng ở cặp `admin_*` bên dưới và không ghi đè cột này | Mặc định `ACTIVE` khi tạo. Chỉ Admin được thay đổi `status`, không phải customer | FR-AUTH-02; FR-AUTH-05; FR-AUTH-06 |
| `admin_locked_at` | `TIMESTAMPTZ NULL` | Thời điểm Admin khóa tài khoản (SPARK-237). Khác `locked_until` (khóa tạm do brute-force). `NULL` = không bị khóa bởi Admin | Application gán `NOW()` khi action `LOCK_USER` commit; xóa khi `UNLOCK_USER` | FR-AUTH-02; FR-AUTH-06 |
| `admin_locked_reason` | `VARCHAR(500) NULL` | Lý do bắt buộc của lần khóa bởi Admin; dùng cho audit và hiển thị an toàn | Lấy từ `reason` của request, đã trim và không rỗng | FR-AUTH-06 |
| `admin_disabled_at` | `TIMESTAMPTZ NULL` | Thời điểm Admin vô hiệu hóa tài khoản (SPARK-237). Độc lập với khóa và với trạng thái duyệt/provisioning. `NULL` = không bị vô hiệu hóa bởi Admin | Application gán `NOW()` khi `DISABLE_USER` commit; xóa khi `RE_ENABLE_USER` | FR-AUTH-06 |
| `admin_disabled_reason` | `VARCHAR(500) NULL` | Lý do bắt buộc của lần vô hiệu hóa bởi Admin | Lấy từ `reason` của request, đã trim và không rỗng | FR-AUTH-06 |
| `created_at` | `TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP` | Thời điểm tạo bản ghi. Dùng cho audit và báo cáo | Tự sinh bởi database tại thời điểm INSERT | §4.3 (Audit); FR-AUTH-05 |
| `updated_at` | `TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP` | Thời điểm cập nhật bản ghi lần cuối. Cần được cập nhật thủ công bởi Application mỗi khi có UPDATE | Application cập nhật = `NOW()` tại mỗi UPDATE | — |
| `deleted_at` | `TIMESTAMPTZ NULL` | **Soft-delete**: thời điểm xóa logic. `NULL` = chưa xóa; có giá trị = đã xóa. Cho phép giữ lại lịch sử và toàn vẹn dữ liệu tham chiếu | Application gán = `NOW()` thay vì DELETE vật lý | FR-AUTH-03; §5.1 (Data retention) |

### 2.4 Constraints & Indexes

| Tên / Index | Định nghĩa / Cột | Ý nghĩa |
|---|---|---|
| `chk_users_status` | `CHECK (status IN ('ACTIVE', 'INACTIVE', 'LOCKED', 'PENDING_APPROVAL', 'PENDING_VERIFICATION', 'REJECTED'))` | Giới hạn trạng thái tài khoản hợp lệ |
| `uq_active_user_phone` | `UNIQUE(phone) WHERE deleted_at IS NULL` | Đảm bảo mỗi số điện thoại chỉ thuộc về một user chưa bị xóa; cho phép tái sử dụng số điện thoại sau soft-delete |
| `uq_active_user_email_normalized` | `UNIQUE(lower(email)) WHERE deleted_at IS NULL AND email IS NOT NULL` | Case-insensitive uniqueness cho email; `lower()` tránh trường hợp `User@email.com` và `user@email.com` bị coi là khác nhau |
| `idx_users_status` | `status` | Tra cứu/lọc danh bạ theo trạng thái lifecycle |
| `chk_users_admin_lock_pair` | `CHECK ((admin_locked_at IS NULL AND admin_locked_reason IS NULL) OR (admin_locked_at IS NOT NULL AND admin_locked_reason IS NOT NULL AND length(btrim(admin_locked_reason)) > 0))` | Cặp khóa Admin phải cùng NULL hoặc cùng có giá trị với lý do không rỗng |
| `chk_users_admin_disable_pair` | `CHECK ((admin_disabled_at IS NULL AND admin_disabled_reason IS NULL) OR (admin_disabled_at IS NOT NULL AND admin_disabled_reason IS NOT NULL AND length(btrim(admin_disabled_reason)) > 0))` | Cặp vô hiệu hóa Admin phải cùng NULL hoặc cùng có giá trị với lý do không rỗng |

---

---

## 3. Bảng `tenants` — Doanh nghiệp / Tổ chức bãi xe

### 3.1 Mục đích nghiệp vụ

Quản lý thông tin **pháp nhân doanh nghiệp hoặc đơn vị vận hành bãi xe**. Theo kiến trúc chuẩn hóa v1.0 RC3, thực thể `tenants` thuộc quyền sở hữu chính thức của User & Access Service:
- Lưu trữ thông tin pháp lý, mã doanh nghiệp, mã số thuế và thông tin liên hệ.
- Là đơn vị tổ chức cha sở hữu các tài khoản Owner/Operator (`accounts.tenant_id`).
- Được liên kết với đơn đăng ký bãi xe `owner_applications`.
- Các service khác (Facility, Operations, Payment) chỉ lưu `tenant_id` dưới dạng **Logical Reference**.

### 3.2 Traceability Mapping

| Mã yêu cầu | Loại | Nội dung liên quan |
|---|---|---|
| **FR-AUTH-05** | C | Phê duyệt đăng ký doanh nghiệp chủ bãi |
| **C-23** | — | Thông tin pháp nhân: business name, contact info |
| **BR-AUTH-01** | — | Scope tổ chức và phân quyền đa người thuê (Multi-tenancy) |

### 3.3 Bảng thuộc tính chi tiết

| Tên Cột | Kiểu & Ràng buộc | Ý nghĩa nghiệp vụ | Nguồn gốc dữ liệu / Cách sinh | Mapping SRS |
|---|---|---|---|---|
| `id` | `UUID PK DEFAULT uuid_generate_v4()` | Định danh duy nhất của tổ chức/tenant | Tự sinh bởi `uuid_generate_v4()` | FR-AUTH-05 |
| `code` | `VARCHAR(50) NOT NULL` | Mã định danh doanh nghiệp (viết hoa, không dấu, duy nhất) | Do Admin/Owner thiết lập khi duyệt đơn | C-23 |
| `name` | `VARCHAR(255) NOT NULL` | Tên pháp nhân công ty / doanh nghiệp | Lấy từ `owner_applications.business_name` | FR-AUTH-05 |
| `contact_email` | `VARCHAR(255) NOT NULL` | Email liên hệ chính thức của tổ chức | Do Owner cung cấp lúc đăng ký | FR-AUTH-05 |
| `contact_phone` | `VARCHAR(20) NOT NULL` | Số điện thoại đại diện doanh nghiệp | Do Owner cung cấp lúc đăng ký | FR-AUTH-05 |
| `tax_code` | `VARCHAR(50) NULL` | Mã số thuế của doanh nghiệp | Do Owner cung cấp | C-23 |
| `status` | `VARCHAR(50) NOT NULL DEFAULT 'ACTIVE'` | Trạng thái hoạt động: `ACTIVE`, `INACTIVE`, `SUSPENDED` | Quản lý bởi Admin | BR-AUTH-01 |
| `created_at` | `TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP` | Thời điểm tạo bản ghi | Database tự sinh | — |
| `updated_at` | `TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP` | Thời điểm cập nhật cuối | Application cập nhật | — |
| `deleted_at` | `TIMESTAMPTZ NULL` | Soft-delete timestamp | Application cập nhật | — |

### 3.4 Constraints & Indexes

| Tên / Index | Định nghĩa / Cột | Ý nghĩa |
|---|---|---|
| `uq_active_tenant_code` | `UNIQUE(code) WHERE deleted_at IS NULL` | Đảm bảo mã tenant duy nhất cho các tổ chức đang hoạt động |
| `idx_tenants_status` | `status` | Tối ưu lọc tenant theo trạng thái |

## 4. Bảng `accounts` — Tài khoản vận hành theo ngữ cảnh

### 3.1 Mục đích nghiệp vụ

Tách bạch **định danh con người** (`users`) khỏi **ngữ cảnh vận hành**. Một người (user) có thể có nhiều account gắn với các tenant/site khác nhau. Ví dụ: một cá nhân vừa là Driver (account không gắn tenant) vừa là Operator của Parking Lot A (account gắn `tenant_id` của A). Mỗi Account có đúng một Role qua `accounts.role_code`; `operator_grants` tham chiếu đến `accounts.id`, không phải `users.id`. Account gắn với session là nguồn quyền hiện tại; account khác của cùng User không thay thế được account đã bị khóa, vô hiệu hóa, xóa hoặc đổi role.

### 3.2 Traceability Mapping

| Mã yêu cầu | Loại | Nội dung liên quan |
|---|---|---|
| **FR-AUTH-02** | C | Authentication và authorization scope — "current account access state" được kiểm tra tại mỗi protected request |
| **FR-AUTH-04** | R | Operator provisioning, lot assignment: Owner tạo account Operator và gắn vào tenant/site |
| **FR-AUTH-06** | C | Với mỗi protected operation: kiểm tra `accounts.status` của account đang hành động |
| **§2.3.1** | — | Permission matrix: mọi permission đều có scope "Own account" / "Assigned lot" — scope này được biểu diễn qua `tenant_id`/`site_id` của account |
| **US-D08** | US | Driver tạo account cá nhân |
| **US-OW03** | US | Owner tạo và quản lý account Operator |

### 3.3 Bảng thuộc tính chi tiết

| Tên Cột | Kiểu & Ràng buộc | Ý nghĩa nghiệp vụ | Nguồn gốc dữ liệu / Cách sinh | Mapping SRS |
|---|---|---|---|---|
| `id` | `UUID PK DEFAULT uuid_generate_v4()` | Định danh account; đây là ID được dùng trong `operator_grants`, `vehicles`, session binding, và là `account_id` được lưu dưới dạng Logical ID ở Reservation/Payment Service | Tự sinh bởi `uuid_generate_v4()` | FR-AUTH-02; FR-AUTH-06 |
| `user_id` | `UUID NOT NULL` | FK vật lý đến `users.id`; liên kết account với con người sở hữu nó | Gán bằng `users.id` của user đang đăng nhập/được tạo tài khoản | FR-AUTH-02 |
| `role_code` | `VARCHAR(50) NOT NULL` | Một vai trò duy nhất của Account; FK đến `roles.code` với `ON DELETE RESTRICT`; không unique | Gán trực tiếp khi tạo account trong registration/provisioning/bootstrap | FR-AUTH-04; FR-AUTH-05; FR-AUTH-06 |
| `tenant_id` | `UUID NULL` | **FK nội bộ** trỏ đến `tenants.id` trong UserDb (`ON DELETE SET NULL`). `NULL` với Driver account (không thuộc tenant nào). Khác `NULL` với Owner/Operator account | Gán khi duyệt Owner application hoặc khi Owner tạo Operator account; đảm bảo tính toàn vẹn tổ chức | §2.3.1; FR-AUTH-04 |
| `site_id` | `UUID NULL` | **Cross-service Logical ID** trỏ đến `parking_sites.id` trong Parking Service DB. Dùng để giới hạn scope của Operator vào một site cụ thể. `NULL` với Owner account (scope toàn tenant) | Được gán khi Owner assign Operator vào site cụ thể | §2.3.1 (OPERATOR_MANAGE scope) |
| `admin_disabled_at` | `TIMESTAMPTZ NULL` | Thời điểm Admin vô hiệu hóa riêng Account này (SPARK-237); chỉ chặn Account đó, các Account khác cùng User vẫn độc lập | Application gán `NOW()` khi `DISABLE_ACCOUNT` commit; xóa khi `RE_ENABLE_ACCOUNT` | FR-AUTH-06 |
| `admin_disabled_reason` | `VARCHAR(500) NULL` | Lý do bắt buộc của lần vô hiệu hóa Account | Lấy từ `reason` của request, đã trim và không rỗng | FR-AUTH-06 |
| ~~`permissions`~~ | **Đã xóa (SPARK-237)** | Mảng permission cấp Account đã bị loại bỏ; quyền hiện tại suy ra từ `role_code` và site scope, không từ cột này | — | — |
| `status` | `VARCHAR(50) NOT NULL DEFAULT 'ACTIVE'` | Trạng thái vòng đời của account trong ngữ cảnh này. Hoạt động độc lập với `users.status` — một user ACTIVE có thể có account LOCKED tại một tenant cụ thể. FR-AUTH-06 yêu cầu kiểm tra **cả hai** | Mặc định `ACTIVE`; Owner/Admin có thể thay đổi | FR-AUTH-02; FR-AUTH-06 |
| `created_at` | `TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP` | Thời điểm tạo account | Tự sinh bởi database | — |
| `updated_at` | `TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP` | Thời điểm cập nhật lần cuối | Application cập nhật tại mỗi UPDATE | — |
| `deleted_at` | `TIMESTAMPTZ NULL` | Soft-delete: cho phép xóa logic account mà không mất dữ liệu lịch sử | Application gán = `NOW()` thay vì DELETE vật lý | §5.1 |

### 3.4 Constraints & Indexes

| Tên / Index | Định nghĩa / Cột | Ý nghĩa |
|---|---|---|
| `FK_accounts_users` | `REFERENCES users(id) ON DELETE CASCADE` | Xóa user thì xóa luôn toàn bộ account của user đó |
| `accounts_role_code_fkey` | `FOREIGN KEY (role_code) REFERENCES roles(code) ON DELETE RESTRICT` | Không cho xóa Role đang được Account tham chiếu; Account bắt buộc có một Role hợp lệ |
| `chk_accounts_status` | `CHECK (status IN ('ACTIVE', 'INACTIVE', 'LOCKED', 'PENDING_APPROVAL', 'PENDING_VERIFICATION'))` | Giới hạn trạng thái account hợp lệ |
| `chk_accounts_admin_disable_pair` | `CHECK ((admin_disabled_at IS NULL AND admin_disabled_reason IS NULL) OR (admin_disabled_at IS NOT NULL AND admin_disabled_reason IS NOT NULL AND length(btrim(admin_disabled_reason)) > 0))` | Cặp vô hiệu hóa Admin của Account phải cùng NULL hoặc cùng có giá trị với lý do không rỗng |
| `idx_accounts_status` | `status` | Tra cứu Account theo trạng thái lifecycle |
| `idx_accounts_user_id` | `user_id` | Tra cứu nhanh toàn bộ account của một user |
| `idx_accounts_role_code` | `role_code` (nonunique) | Tra cứu Account theo Role; nhiều Account được phép dùng cùng Role |
| `idx_accounts_tenant_id` | `tenant_id` | Liệt kê toàn bộ account thuộc một tenant (dùng khi Owner/Admin quản lý) |
| `idx_accounts_site_id` | `site_id` | Liệt kê account Operator được gắn vào một site cụ thể |
| `AK_accounts_id_user_id` | `UNIQUE (id, user_id)` | Principal key cho composite session ownership FK; không giới hạn số Account của một User |

### 4.5 Ghi chú Quan hệ & Cross-service

- `tenant_id` là **FK nội bộ** tham chiếu tới `tenants.id` ngay trong `UserDb` (`ON DELETE SET NULL`).
- `site_id` là **Logical ID** tham chiếu tới `parking_sites.id` trong Facility & Visualization Service (`FacilityDb`). User & Access Service không enforce FK vật lý xuyên database.
- Tính nhất quán với `site_id` được đảm bảo bằng API validation và RabbitMQ integration events (`SiteCreated`, `SiteDeleted`).

---

## 5. Bảng `roles` — Danh mục vai trò

### 4.1 Mục đích nghiệp vụ

Lưu định nghĩa chuẩn (master data) các vai trò trong hệ thống. Đây là bảng tĩnh, được seed **7 mã** khi deploy: 4 mã actor theo SRS (`DRIVER`, `OWNER`, `OPERATOR`, `ADMIN`) và 3 mã runtime bổ sung (`BUSINESS_OWNER`, `SITE_OPERATOR`, `PLATFORM_ADMIN`) do UserService dùng trong luồng Owner/Operator/Admin. Ba mã bổ sung là deviation đã được phê tại T4 (D4/U1) và được giữ nguyên. `accounts.role_code` có FK trực tiếp tới `roles.code`; Role không có UUID identity.

| SRS actor (§2.3) | Runtime role code(s) | Nơi dùng |
|---|---|---|
| Driver | `DRIVER` | Đăng ký/đăng nhập driver |
| Operator | `OPERATOR`, `SITE_OPERATOR` | `SITE_OPERATOR` do `OperatorProvisioningService` gán |
| Owner | `OWNER`, `BUSINESS_OWNER` | `BUSINESS_OWNER` do `OwnerRegistrationService` gán |
| Admin | `ADMIN`, `PLATFORM_ADMIN` | `PLATFORM_ADMIN` dùng trong UserManagement/AccessToken |

The recorded role table and aliases remain schema facts. D05 excludes MVP role management; assignment is fixed by approved registration/activation, with no elevation/demotion endpoint. The Admin bootstrap assigns `ADMIN` directly to its Account. The single seeded Admin product requirement remains under DB26; this role refactor does not add a new singleton constraint or redesign bootstrap behavior.

### 4.2 Traceability Mapping

| Mã yêu cầu | Loại | Nội dung liên quan |
|---|---|---|
| **FR-AUTH-03** | C | Chỉ role phù hợp mới được phép thực hiện profile-edit |
| **FR-AUTH-06** | C | Mỗi protected operation kiểm tra `accounts.role_code`, current access state, permission và resource scope tương ứng |
| **§2.3** | — | Định nghĩa 4 actor: Driver, Operator, Owner, Admin. Runtime dùng 7 role code: 4 mã actor gốc + 3 alias (`BUSINESS_OWNER`, `SITE_OPERATOR`, `PLATFORM_ADMIN`) |
| **§2.3.1** | — | Permission matrix xác định capability của từng role |

### 4.3 Bảng thuộc tính chi tiết

| Tên Cột | Kiểu & Ràng buộc | Ý nghĩa nghiệp vụ | Nguồn gốc dữ liệu / Cách sinh | Mapping SRS |
|---|---|---|---|---|
| `code` | `VARCHAR(50) PK` | Mã định danh vai trò; được `accounts.role_code` tham chiếu trực tiếp. Ví dụ: `'DRIVER'`, `'OPERATOR'`, `'OWNER'`, `'ADMIN'`, `'BUSINESS_OWNER'`, `'SITE_OPERATOR'`, `'PLATFORM_ADMIN'` | Seed cứng khi deploy; không do user tạo ra | FR-AUTH-06; §2.3 |
| `name` | `VARCHAR(100) NOT NULL` | Tên hiển thị của vai trò. Ví dụ: `'Tài xế'`, `'Nhân viên vận hành'`, `'Chủ bãi đỗ xe'`, `'Quản trị hệ thống'` | Seed cứng khi deploy | §2.3 |
| `description` | `TEXT NULL` | Mô tả chi tiết trách nhiệm và quyền hạn của vai trò; dùng cho mục đích tài liệu hóa | Seed cứng khi deploy | §2.3.1 (Permission Matrix) |
| `created_at` | `TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP` | Thời điểm tạo bản ghi role | Tự sinh bởi database | — |
| `updated_at` | `TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP` | Thời điểm cập nhật lần cuối | Application cập nhật tại mỗi UPDATE | — |

---

## 6. Quan hệ Account → Role và kiểm tra quyền

Quan hệ là **Account N : 1 Role**: mỗi Account bắt buộc có đúng một `role_code`, nhiều Account được dùng cùng một Role. User vẫn có thể có nhiều Account cho các ngữ cảnh tenant/site khác nhau. Schema clean-install không có bảng trung gian hoặc timestamp gán role riêng; `accounts.created_at` tiếp tục là thời điểm tạo Account.

Registration, provisioning và bootstrap ghi `role_code` cùng Account. SQL seed giữ nguyên 7 Role code; Driver dùng `DRIVER`, Owner provisioning dùng `BUSINESS_OWNER`, Operator provisioning dùng `SITE_OPERATOR`, Admin bootstrap dùng `ADMIN`. Các Account/tenant/site/grant liên quan tiếp tục giữ quan hệ hiện có.

Luồng protected request dùng `ICurrentActor` → `ICurrentAccessService` → `CurrentAccessContext`. Persistence trả về trạng thái User, đúng Account gắn với session, Role hiện tại và session; Application quyết định tính hợp lệ, role/token consistency, action permission và resource scope. Mutation được bảo vệ giữ thứ tự khóa **User → Account → Role → Session**; khóa Account bảo vệ `role_code`, không cần khóa một bản ghi gán role riêng. Xem [SPARK-248 implementation review](../../../04-testing/reports/SPARK-248/own-profile-review.md).

`accounts.permissions` và `operator_grants.permissions` đã bị loại bỏ bởi SPARK-237. Quyền hiện tại được suy ra từ `role_code` của Account, site scope được phân công và trạng thái khóa/vô hiệu hóa; không còn mảng permission lưu trữ. Role không thay thế kiểm tra quyền hành động hoặc tenant/site/lot scope. Một Account khác cùng User chỉ được tham gia scope theo quy tắc membership cùng User/cùng Role rõ ràng; không được cứu một session-bound Account không còn hợp lệ hoặc cho mượn Role khác. Admin không tự động có quyền vận hành hay tài chính. Own-profile dùng current access cho tất cả role được hỗ trợ; role/status/permissions không được tự sửa qua profile.

---

## 7. Bảng `vehicles` — Phương tiện của Driver

### 6.1 Mục đích nghiệp vụ

Lưu trữ hồ sơ phương tiện đã đăng ký của Driver. Đây là nguồn thông tin phương tiện chính thống để:
- Nhận diện xe tại cổng ra/vào bằng LPR (khớp `normalized_plate`).
- Kiểm tra tính tương thích phương tiện với slot khi đặt chỗ.
- Liên kết phương tiện với reservation/session tại Reservation Service.

Lưu ý: Phương tiện không có biển số (xe không biển) **không** tạo bản ghi `vehicles` — chúng sử dụng ticket reference do Operator tạo trong Parking Session (FR-VEH-03).

### 6.2 Traceability Mapping

| Mã yêu cầu | Loại | Nội dung liên quan |
|---|---|---|
| **FR-VEH-01** | C | Driver có thể liệt kê và sửa phương tiện đã đăng ký; SmartPark lưu cả `original_plate` và `normalized_plate` |
| **FR-VEH-03** | C | Phương tiện không biển số dùng Operator-managed session/ticket, không tạo bản ghi vehicles |
| **FR-VEH-04** | C | Validate tính tương thích phương tiện-slot theo §3.4.3; `vehicle_type` là trường dữ liệu cốt lõi cho việc này |
| **§3.1.3** | — | Mỗi xe phải có license plate, vehicle type, vehicle image; validate format biển số Việt Nam; lưu cả raw và normalized value |
| **BR-VEH-01** | — | Normalized plated-vehicle storage: lưu cả original và canonical normalized plate |
| **§5.1** | — | Thông tin xe liên quan đến Thông tư 79/2024/TT-BCA (đăng ký và biển số xe) |
| **US-D09** | US | "Là Driver, tôi muốn đăng ký và quản lý thông tin phương tiện của mình" |
| **US-O01** | US | Operator sử dụng thông tin xe khi check-in (áp dụng FR-VEH-04) |

### 6.3 Bảng thuộc tính chi tiết

| Tên Cột | Kiểu & Ràng buộc | Ý nghĩa nghiệp vụ | Nguồn gốc dữ liệu / Cách sinh | Mapping SRS |
|---|---|---|---|---|
| `id` | `UUID PK DEFAULT uuid_generate_v4()` | Định danh duy nhất của phương tiện. Được dùng làm Logical ID khi Reservation/IoT Service cần tham chiếu đến phương tiện cụ thể | Tự sinh bởi `uuid_generate_v4()` | FR-VEH-01 |
| `account_id` | `UUID NULL` | FK đến account của Driver sở hữu xe. `NULL`: cho phép giữ lại bản ghi phương tiện ngay cả khi account bị xóa — bảo toàn lịch sử parking session | Gán bằng `accounts.id` của Driver khi đăng ký xe | FR-VEH-01; §3.1.3 |
| `original_plate` | `VARCHAR(30) NOT NULL` | Biển số xe **đúng như người dùng nhập**, bao gồm dấu cách, ký tự hoa/thường. Lưu trữ cho mục đích hiển thị và audit. Không dùng để matching | Do Driver nhập, được validate format theo Thông tư 79/2024/TT-BCA trước khi lưu | FR-VEH-01; §3.1.3; §5.1 |
| `normalized_plate` | `VARCHAR(20) NOT NULL` | Biển số xe **đã chuẩn hóa** (canonical form): loại bỏ dấu cách, chuyển hoa, chuẩn hóa format. Đây là giá trị dùng để **khớp với LPR** và kiểm tra trùng lặp (`EXCLUDE` constraint tại `reservations`, `monthly_passes`) | Sinh từ `original_plate` bởi lớp Application (normalization logic theo Thông tư 79/2024/TT-BCA) trước khi INSERT | FR-VEH-01; §3.1.3; BR-VEH-01 |
| `vehicle_type` | `VARCHAR(50) NOT NULL DEFAULT 'CAR'` | Loại phương tiện; quyết định tính tương thích với slot khi đặt chỗ. Motorcycle được hỗ trợ trong MVP. EV charging không phải function của hệ thống | Do Driver chọn khi đăng ký xe | FR-VEH-04; §3.1.3; FR-VEH-03 |
| `image_url` | `TEXT NULL` | URL ảnh phương tiện (mặt trước, thấy rõ biển số). Dùng cho mục đích nhận diện thủ công và LPR (§6.2) | Legacy URL column; target is authorized User-owned upload/asset reference, not arbitrary remote URL; `NULL` nếu chưa có ảnh | §3.1.3; §6.2 |
| `created_at` | `TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP` | Thời điểm đăng ký phương tiện | Tự sinh bởi database | FR-VEH-01 |
| `updated_at` | `TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP` | Thời điểm cập nhật lần cuối | Application cập nhật tại mỗi UPDATE | — |
| `deleted_at` | `TIMESTAMPTZ NULL` | Soft-delete phương tiện. Driver có thể "xóa" xe khỏi danh sách nhưng dữ liệu phải được giữ để tham chiếu từ lịch sử parking session | Application gán = `NOW()` thay vì DELETE vật lý | §5.1; FR-VEH-01 |

### 6.4 Constraints & Indexes

| Tên / Index | Định nghĩa / Cột | Ý nghĩa |
|---|---|---|
| `FK_vehicles_accounts` | `REFERENCES accounts(id) ON DELETE SET NULL` | `SET NULL` thay vì CASCADE là quyết định quan trọng để duy trì audit trail |
| `chk_vehicles_type` | `CHECK (vehicle_type IN ('CAR', 'MOTORCYCLE', 'OVERSIZED'))` | Ràng buộc loại phương tiện hợp lệ chuẩn v1.0 |
| `uq_active_vehicle_plate` | `UNIQUE(normalized_plate) WHERE deleted_at IS NULL` | Đảm bảo mỗi biển số xe đã chuẩn hóa chỉ được kích hoạt bởi 1 tài khoản chưa bị xóa tại một thời điểm |
| `idx_vehicles_account_id` | `account_id` | Tra cứu nhanh danh sách xe của một Driver |

### 6.5 Ghi chú Cross-service

D12 target: removal is soft only, retains vehicle/account binding history and rejects invalidation while active dependencies remain unresolved. Existing `deleted_at`, active-plate uniqueness and `ON DELETE SET NULL` are not proof of the full guard/history workflow. Removal is not transfer approval; hard cleanup follows approved retention (DB30).


`normalized_plate` là **khóa đối sánh** quan trọng nhất giữa User Service và các service khác:
- **Reservation Service** (`reservations.normalized_plate`, `monthly_passes.normalized_plate`): được cache tại bảng reservation để tránh query ngược về User Service tại mỗi EXCLUDE constraint check.
- **IoT Service** (`lpr_events`): LPR trả về plate text, Reservation Service dùng để tra cứu phương tiện.
- Cơ chế: User Service publish event `VehicleRegistered` / `VehiclePlateUpdated` khi plate thay đổi; các service liên quan consume để cập nhật cache.

---

## 8. Bảng `user_refresh_tokens` — Vòng đời Token xác thực

### 7.1 Mục đích nghiệp vụ

Quản lý vòng đời của cặp token JWT (Access Token + Refresh Token) theo yêu cầu §3.1.4:
- Access Token target: **15 phút**; no DDL type/default change is implied.
- Refresh session target: **7 ngày tuyệt đối**, inactivity **24 giờ**; rotation does not extend the absolute deadline (DB26).
- Hỗ trợ revocation: khi logout, `is_revoked = true` để invalidate token ngay lập tức mà không cần đợi hết hạn.
- Liên kết device/IP để phát hiện đăng nhập bất thường.

Base01 định nghĩa vòng đời token, binding `(account_id, user_id)` tới đúng Account và chủ sở hữu, immutability trigger, replay proof, và MassTransit framework state. Session mới bắt buộc được Application gắn Account. Cột `account_id` vẫn nullable để giữ nguyên legacy rows; các session thiếu binding phải đăng nhập lại và không được backfill bằng cách đoán Account. Fresh setup applies only base01; the read-only verifier checks the resulting schema. Existing/partial databases require a separately reviewed migration.

### 7.2 Traceability Mapping

| Mã yêu cầu | Loại | Nội dung liên quan |
|---|---|---|
| **FR-AUTH-02** | C | Logout phải terminate session/renewal; revoked token không được authorize subsequent request |
| **FR-AUTH-06** | C | Token hợp lệ không đủ nếu account bị lock — cần kiểm tra `is_revoked` + `users.status` + `accounts.status` |
| **§3.1.4** | — | Access 15 phút; refresh absolute 7 ngày/inactivity 24 giờ; MFA TOTP optional |
| **§4.3** | NFR | JWT RS256; token expiry values |

### 7.3 Bảng thuộc tính chi tiết

| Tên Cột | Kiểu & Ràng buộc | Ý nghĩa nghiệp vụ | Nguồn gốc dữ liệu / Cách sinh | Mapping SRS |
|---|---|---|---|---|
| `id` | `UUID PK DEFAULT uuid_generate_v4()` | Định danh duy nhất của bản ghi token | Tự sinh bởi `uuid_generate_v4()` | — |
| `user_id` | `UUID NOT NULL` | FK đến user sở hữu token, đồng thời thuộc composite Account ownership FK; bất biến sau khi tạo session | Gán bằng `users.id` của user đang đăng nhập | FR-AUTH-02 |
| `account_id` | `UUID NULL` | Account chính xác gắn session; cùng `user_id` tham chiếu `accounts(id,user_id)`. NULL chỉ tương thích lưu trữ legacy session không còn dùng để truy cập | Application chọn Account hợp lệ khi login; refresh giữ nguyên binding | FR-AUTH-02; FR-AUTH-06 |
| `token_hash` | `VARCHAR(255) NOT NULL` | Giá trị băm của Refresh Token (plain-text Refresh Token **không** được lưu) | Sinh bởi Application: `SHA-256(raw_refresh_token)` | §4.3 (Security) |
| `device_info` | `VARCHAR(255) NULL` | Thông tin thiết bị (user-agent string, tên thiết bị). Dùng để hiển thị danh sách session | Trích xuất từ HTTP `User-Agent` header | §4.3 (Security monitoring) |
| `ip_address` | `VARCHAR(45) NULL` | IP của client tại thời điểm đăng nhập | Trích xuất từ request tại API Gateway / Application | §4.3 |
| `expires_at` | `TIMESTAMPTZ NOT NULL` | Thời điểm Refresh Token hết hạn | Target: absolute session-start + 7 days; enforce 24-hour inactivity separately; mapping pending DB26 | §3.1.4; §4.3 |
| `access_token_id` | `UUID NOT NULL` | Định danh duy nhất của Access Token tương ứng (JWT claim `jti`) | Sinh bởi Application khi tạo JWT; gán vào JWT claim `jti` | FR-AUTH-02; §3.1.4 |
| `access_expires_at` | `TIMESTAMPTZ NOT NULL` | Thời điểm Access Token hết hạn | Target: issuance + 15 minutes; DB26 alignment pending | §3.1.4; §4.3 |
| `last_refreshed_at` | `TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP` | Mốc refresh gần nhất phục vụ inactivity policy | Set on session creation and updated on successful refresh | §3.1.4 |
| `is_revoked` | `BOOLEAN NOT NULL DEFAULT false` | Cờ revocation: `true` khi token bị vô hiệu hóa trước hạn | Application set = `true` tại logout hoặc force-revoke | FR-AUTH-02; FR-AUTH-06 |
| `created_at` | `TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP` | Thời điểm cấp token (login time) | Tự sinh bởi database | — |
| `updated_at` | `TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP` | Thời điểm cập nhật (thường là khi revoke) | Application cập nhật khi `is_revoked` thay đổi | — |

### 7.4 Constraints & Indexes

| Tên / Index | Định nghĩa / Cột | Ý nghĩa |
|---|---|---|
| `FK_user_refresh_tokens_users` | `REFERENCES users(id) ON DELETE CASCADE` | Xóa user thì xóa toàn bộ token |
| `FK_user_refresh_tokens_accounts_account_id_user_id` | `FOREIGN KEY (account_id, user_id) REFERENCES accounts(id, user_id) ON DELETE RESTRICT` | Không cho session gắn Account của User khác; không xóa Account đang được session tham chiếu |
| `IX_user_refresh_tokens_account_id_user_id` | `(account_id, user_id)` | Tra cứu binding và hỗ trợ FK |
| `tr_auth_session_account_binding` | `BEFORE UPDATE OF account_id, user_id` | Từ chối thay đổi Account/User binding, kể cả NULL legacy; không chặn token rotation/revocation hợp lệ |
| `uq_user_refresh_tokens_hash` | `UNIQUE(token_hash)` | Unique token hash |
| `uq_user_refresh_tokens_access` | `UNIQUE(access_token_id)` | Unique access token ID |
| `chk_expires_at_valid` | `CHECK (expires_at > created_at)` | Đảm bảo token không bao giờ được tạo với `expires_at` trong quá khứ |
| `idx_user_refresh_tokens_user_id` | `user_id` | Tra cứu toàn bộ token của một user (dùng khi logout tất cả thiết bị) |
| `idx_user_refresh_tokens_expires_at` | `expires_at` | Hỗ trợ cleanup job: xóa hàng loạt token đã hết hạn |

`rotated_session_proofs` stores consumed access-token IDs and their session/user proof data so refresh replay checks remain available after token rotation. Its `session_id` and `user_id` foreign keys cascade on deletion; the table and indexes are part of canonical base01.

---

## 9. Bảng `driver_registrations` — Đăng ký OTP cho Driver

### 8.1 Mục đích nghiệp vụ

V11-06/D06 target: mandatory consented simulated VNeID is part of Driver registration; OTP verification does not auto-login. Shared login/current-state/MFA gates remain required (DB26).


Quản lý luồng xác minh OTP trong quá trình đăng ký tài khoản Driver. Bảng này lưu trạng thái của OTP hiện tại, bao gồm: mã băm, kênh gửi, thời hạn, số lần thất bại, và khóa chống gửi lại quá nhanh. Một user chỉ có **một** bản ghi đăng ký tại một thời điểm (`UNIQUE user_id`).

### 8.2 Traceability Mapping

| Mã yêu cầu | Loại | Nội dung liên quan |
|---|---|---|
| **FR-AUTH-01** | C | Đăng ký bằng phone hoặc email → gửi OTP → xác minh theo §3.1.1 |
| **§3.1.1** | — | OTP valid 5 phút; sau 3 lần nhập sai → khóa 15 phút; hỗ trợ resend |
| **§4.3** | NFR | OTP Expiry 5 phút; Account Lockout 15 phút/3 lần thất bại |
| **US-D08** | US | Driver đăng ký tài khoản mới |

### 8.3 Bảng thuộc tính chi tiết

| Tên Cột | Kiểu & Ràng buộc | Ý nghĩa nghiệp vụ | Nguồn gốc dữ liệu / Cách sinh | Mapping SRS |
|---|---|---|---|---|
| `id` | `UUID PK DEFAULT uuid_generate_v4()` | Định danh bản ghi đăng ký | Tự sinh bởi `uuid_generate_v4()` | — |
| `user_id` | `UUID NOT NULL` | FK đến user đang trong quá trình đăng ký | Gán bằng `users.id` khi tạo user mới | FR-AUTH-01 |
| `channel` | `VARCHAR(10) NOT NULL` | Kênh gửi OTP: `'email'` hoặc `'sms'` | Do user chọn | FR-AUTH-01; §3.1.1 |
| `code_hash` | `TEXT NOT NULL` | Giá trị băm của OTP | Sinh bởi Application | FR-AUTH-01; §4.3 |
| `expires_at` | `TIMESTAMPTZ NOT NULL` | Thời điểm OTP hết hạn | Tính bởi Application = `NOW() + INTERVAL '5 minutes'` | §3.1.1; §4.3 |
| `resend_available_at` | `TIMESTAMPTZ NOT NULL` | Thời điểm user được phép yêu cầu gửi lại OTP | Tính bởi Application = `NOW() + INTERVAL '1-2 minutes'` | §3.1.1 |
| `failed_attempts` | `INTEGER NOT NULL DEFAULT 0` | Số lần nhập OTP sai liên tiếp | Tăng 1 mỗi lần user nhập OTP sai | §3.1.1; §4.3 |
| `locked_until` | `TIMESTAMPTZ NULL` | Thời điểm kết thúc khóa OTP sau khi đạt 3 lần thất bại | Gán = `NOW() + INTERVAL '15 minutes'` khi `failed_attempts` đạt 3 | §3.1.1; §4.3 |
| `verified_at` | `TIMESTAMPTZ NULL` | Thời điểm OTP được xác minh thành công | Gán = `NOW()` khi OTP khớp và còn hạn | FR-AUTH-01 |

### 8.4 Constraints & Indexes

| Tên / Index | Định nghĩa / Cột | Ý nghĩa |
|---|---|---|
| `FK_driver_registrations_users` | `REFERENCES users(id) ON DELETE CASCADE` | Xóa user thì xóa bản ghi đăng ký |
| `uq_driver_registrations_user` | `UNIQUE(user_id)` | Một user chỉ có thể có một luồng OTP đang hoạt động |
| `chk_driver_channel` | `CHECK (channel IN ('email', 'sms'))` | Giới hạn kênh gửi OTP |
| `chk_driver_failed_attempts` | `CHECK (failed_attempts BETWEEN 0 AND 3)` | Giới hạn số lần nhập sai tối đa 3 lần |

---

## 9A. Bảng `system_terms_and_conditions` — Điều khoản và thỏa thuận dịch vụ

### 9A.1 Mục đích nghiệp vụ

Quản lý các phiên bản điều khoản dịch vụ và thỏa thuận pháp lý của hệ thống SmartPark (như chính sách đăng ký Owner, quy định mở Site mới). Bảng này ghi nhận `document_url` và trạng thái `is_active`; these columns alone do not prove protected upload/version evidence or legal acceptance. V11-02 requires User-owned original/replacement document assets and approval-version concurrency (DB25); external agreement must not be fabricated as in-app re-acceptance.

### 9A.2 Traceability Mapping

| Mã yêu cầu | Loại | Nội dung liên quan |
|---|---|---|
| **System Governance** | Direct | Cơ chế quản lý điều khoản và sự đồng thuận pháp lý khi onboard Owner và tạo Site mới |
| **FR-AUTH-05** | C | Đơn đăng ký Owner phải gắn liền với việc chấp thuận điều khoản hệ thống trước khi duyệt |

### 9A.3 Bảng thuộc tính chi tiết

| Tên Cột | Kiểu & Ràng buộc | Ý nghĩa nghiệp vụ | Nguồn gốc dữ liệu / Cách sinh | Mapping SRS |
|---|---|---|---|---|
| `id` | `UUID PK DEFAULT uuid_generate_v4()` | Định danh duy nhất của bản ghi điều khoản | Tự sinh bởi `uuid_generate_v4()` | — |
| `term_code` | `VARCHAR(50) NOT NULL` | Mã loại điều khoản (VD: `'OWNER_ONBOARDING'`, `'NEW_SITE_POLICY'`) | Do Quản trị viên/Hệ thống quy định | System Governance |
| `version` | `VARCHAR(20) NOT NULL` | Phiên bản điều khoản (VD: `'v1.0'`, `'v1.1'`) | Quản trị viên chỉ định khi ban hành văn bản mới | System Governance |
| `title` | `VARCHAR(255) NOT NULL` | Tiêu đề văn bản thỏa thuận / điều khoản | Quản trị viên nhập khi cấu hình | System Governance |
| `document_url` | `TEXT NOT NULL` | Đường dẫn URL tải file PDF/Doc trên Cloud Storage | Legacy storage locator; protected User-owned media mapping pending DB25 | System Governance |
| `is_active` | `BOOLEAN NOT NULL DEFAULT TRUE` | Trạng thái hiệu lực hiện hành của điều khoản | Quản trị viên bật/tắt | System Governance |
| `effective_from` | `TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP` | Thời điểm bắt đầu có hiệu lực pháp lý | Quản trị viên chọn hoặc mặc định thời điểm tạo | System Governance |
| `created_at` | `TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP` | Thời điểm tạo bản ghi | Tự sinh bởi database | — |

### 9A.4 Constraints & Indexes

| Tên / Index | Định nghĩa / Cột | Ý nghĩa |
|---|---|---|
| `uq_system_terms_version` | `UNIQUE (term_code, version)` | Mỗi mã điều khoản chỉ có 1 bản ghi duy nhất cho mỗi phiên bản |

---

## 9B. Bảng `owner_applications` — Đơn đăng ký Chủ bãi xe

### 9B.1 Mục đích nghiệp vụ

Partner Registration retains the Owner role and persists a pending User/Account/application immediately. The combined first-lot setup and consented mandatory VNeID simulation precede email OTP; verified email precedes combined Admin approval/rejection. Approval and successful provisioning precede normal Owner login; lot opening stays separate. Owner onboarding state is represented by the authoritative application, account and provisioning records; there is no generic `users.onboarding_complete` flag. Existing `draft_structure`/terms columns are recorded evidence, not proof of document upload/versioning, simulation or provisioning. DB25–DB27 track those gaps. Additional lots require independent proposal identities; the existing one-per-user constraint must not be misrepresented as supporting that flow.

### 9B.2 Traceability Mapping

| Mã yêu cầu | Loại | Nội dung liên quan |
|---|---|---|
| **FR-AUTH-05** | C | Admin duyệt Owner registration sau khi xác nhận đủ company name, email, phone; role changes remain audited |
| **§3.1.1** | — | Owner registration yêu cầu company name, email, phone; phải qua Admin approval trước khi active |
| **§2.3.1** | — | `ACCOUNT_ADMIN`: Admin approves Owner registration |
| **US-A01** | US | "Là Admin, tôi muốn phê duyệt hoặc từ chối đơn đăng ký chủ bãi xe" |

### 9B.3 Bảng thuộc tính chi tiết

| Tên Cột | Kiểu & Ràng buộc | Ý nghĩa nghiệp vụ | Nguồn gốc dữ liệu / Cách sinh | Mapping SRS |
|---|---|---|---|---|
| `id` | `UUID PK DEFAULT uuid_generate_v4()` | Định danh đơn đăng ký | Tự sinh bởi `uuid_generate_v4()` | — |
| `user_id` | `UUID NOT NULL` | FK đến user nộp đơn | Gán bằng `users.id` của người nộp đơn | FR-AUTH-05 |
| `business_name` | `VARCHAR(255) NOT NULL` | Tên doanh nghiệp/công ty sở hữu bãi đỗ xe (§3.1.1 yêu cầu company name) | Do user nhập khi nộp đơn; phải trùng hoặc liên kết với `users.company_name` | FR-AUTH-05; §3.1.1 |
| `lot_type` | `VARCHAR(30) NOT NULL` | Loại bãi đỗ xe: `'outdoor'`, `'basement'`, `'multi-storey'` | Do Owner chọn trong form đăng ký | §3.2.1 |
| `terms_id` | `UUID NULL` | FK đến `system_terms_and_conditions.id` — phiên bản điều khoản mà Owner đã đọc và đồng thuận | Hệ thống gán ID điều khoản active tại thời điểm submit | System Governance |
| `agreed_at` | `TIMESTAMPTZ NULL` | Thời điểm Owner bấm đồng ý các điều khoản | Do Application gán `NOW()` khi user tick đồng ý | System Governance |
| `agreed_ip` | `VARCHAR(50) NULL` | Địa chỉ IP của Owner tại thời điểm xác nhận điều khoản (Audit Trail) | Client IP từ HTTP Request | §4.3 (Audit) |
| `tenant_id` | `UUID NULL` | FK liên kết đến `tenants.id` được tạo ra sau khi Admin duyệt đơn (`ON DELETE SET NULL`) | Gán bằng ID của tenant mới tạo khi duyệt đơn | FR-AUTH-05 |
| `site_id` | `UUID NULL` | Logical ID của bãi xe được khởi tạo ở trạng thái `PENDING_APPROVAL` bên Facility & Visualization Service | Application sinh trước hoặc lấy từ Facility Service | FR-LOT-01 |
| `draft_structure` | `JSONB NULL` | Snapshot cấu hình bãi dự kiến (Zone, Floor, Capacity) lúc đăng ký | Frontend gửi lên dưới dạng JSON | §3.2.3 |
| `lot_setup` | `JSONB NULL` | Canonical Owner initial-lot setup state | Application stores the approved setup payload | Owner setup |
| `setup_token_hash` | `TEXT NULL` | Hashed, scoped setup credential; raw token is not persisted | Application hashes the issued token | Owner setup |
| `setup_token_expires_at` | `TIMESTAMPTZ NULL` | Expiry of the scoped setup credential | Application assigns expiry | Owner setup |
| `approval_requested_by` | `UUID NULL` | User who requested approval after completing setup | Application records the authenticated requester | Owner setup |
| `status` | `VARCHAR(20) NOT NULL DEFAULT 'pending'` | Trạng thái xử lý đơn. `pending`: chờ Admin xem xét. `approved`: final review approval, distinct from provisioning and operational opening (DB27). `rejected`: bị từ chối | `'pending'` khi tạo; Admin cập nhật thành `'approved'` hoặc `'rejected'` | FR-AUTH-05 |
| `submitted_at` | `TIMESTAMPTZ NOT NULL` | Thời điểm nộp đơn chính thức | Do Application gán = `NOW()` khi user submit | FR-AUTH-05 |
| `reviewed_at` | `TIMESTAMPTZ NULL` | Thời điểm Admin xem xét và ra quyết định. `NULL` khi `status = 'pending'` | Do Application gán = `NOW()` khi Admin cập nhật `status` | FR-AUTH-05 |
| `reviewed_by` | `UUID NULL` | FK đến `users.id` của Admin đã xem xét đơn. `NULL` khi `status = 'pending'` | Gán bằng `users.id` của Admin đang thực hiện review | FR-AUTH-05; §2.3.1 |
| `review_note` | `VARCHAR(2000) NULL` | Ghi chú của Admin khi duyệt hoặc từ chối | Do Admin nhập khi review | FR-AUTH-05 |

### 9B.4 Constraints & Indexes

V11-02/D09 target: only initial pending uploaded documents may be Admin-replaced with actor/time/reason and preserved versions; final approved/rejected records are immutable. Initial rejected email cannot register again; re-enable cannot reverse rejection. Additional-lot Draft as new creates a distinct proposal, identical content allowed and retry-safe. Existing terms consent columns do not establish an applicant re-acceptance workflow (DB25).


| Tên / Index | Định nghĩa / Cột | Ý nghĩa |
|---|---|---|
| `FK_owner_applications_users` | `REFERENCES users(id)` | Khóa ngoại tới user nộp đơn |
| `uq_owner_applications_user` | `UNIQUE(user_id)` | Mỗi user chỉ có thể có một đơn đăng ký |
| `FK_owner_applications_reviewer` | `REFERENCES users(id)` | Khóa ngoại tới Admin duyệt đơn |
| `FK_owner_applications_terms` | `REFERENCES system_terms_and_conditions(id)` | Khóa ngoại tới điều khoản dịch vụ mà Owner đã đồng ý |
| `FK_owner_applications_tenants` | `REFERENCES tenants(id) ON DELETE SET NULL` | Khóa ngoại tới tenant tổ chức tạo sau khi duyệt |
| `idx_owner_applications_tenant_id` | `tenant_id` | Tra cứu đơn đăng ký theo tenant |
| `chk_owner_lot_type` | `CHECK (lot_type IN ('outdoor', 'basement', 'multi-storey'))` | Giới hạn loại bãi hợp lệ |
| `chk_owner_status` | `CHECK (status IN ('pending', 'approved', 'rejected'))` | Giới hạn trạng thái xử lý đơn |
| `chk_owner_review_consistency` | `CHECK ((status = 'pending' AND reviewed_at IS NULL AND reviewed_by IS NULL) OR (status <> 'pending' AND reviewed_at IS NOT NULL AND reviewed_by IS NOT NULL))` | Bảo đảm tính nhất quán: đơn đang xử lý thì chưa có người duyệt, đơn đã xử lý thì phải có người duyệt |

---

## 10. Bảng `operator_grants` — Phân công vận hành bãi

### 10.1 Mục đích nghiệp vụ

Lưu trữ **provenance của việc phân công** một Operator account vào site cụ thể: ai tạo và khi nào. SPARK-237 đã loại bỏ mảng quyền chi tiết (`permissions`) khỏi bảng này. Quyền vận hành hiện được suy ra từ Account `SITE_OPERATOR` đang hoạt động và site scope được phân công, không từ một danh sách quyền lưu trữ. Bảng vẫn là 1-1 với Operator account và giữ giá trị audit của người tạo.

### 10.2 Traceability Mapping

| Mã yêu cầu | Loại | Nội dung liên quan |
|---|---|---|
| **FR-AUTH-04** | R | Operator provisioning và lot assignment: Owner tạo account Operator và gắn vào tenant/site |
| **FR-AUTH-06** | C | Protected operations kiểm tra current Account, site scope được phân công và trạng thái khóa/vô hiệu hóa, không qua mảng permission |
| **§2.3.1** | — | Permission matrix được biểu diễn bằng role + site scope; mảng quyền chi tiết đã bị SPARK-237 loại bỏ |
| **BR-AUTH-01** | — | Scoped roles — lot-scoped assignment |
| **US-OW03** | US | "Là Owner, tôi muốn quản lý nhân viên vận hành và phân công cho họ" |

### 10.3 Bảng thuộc tính chi tiết

| Tên Cột | Kiểu & Ràng buộc | Ý nghĩa nghiệp vụ | Nguồn gốc dữ liệu / Cách sinh | Mapping SRS |
|---|---|---|---|---|
| `account_id` | `UUID PK` | FK đến account Operator được cấp quyền. Dùng làm Primary Key vì mỗi account chỉ có một bộ `operator_grants` (1-1 relationship) | Gán bằng `accounts.id` của Operator account | FR-AUTH-04; §2.3.1 |
| `created_by` | `UUID NOT NULL` | FK đến `users.id` của Owner đã tạo grant | Gán bằng `users.id` của Owner đang thực hiện cấp quyền | FR-AUTH-04; §2.3.1 (audit) |
| `created_at` | `TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP` | Thời điểm cấp quyền; phục vụ audit trail | Tự sinh bởi database | §2.3.1; §4.3 |
| ~~`permissions`~~ | **Đã xóa (SPARK-237)** | Mảng quyền vận hành đã bị loại bỏ; authorization dùng Account role + site scope | — | — |

Bảng không còn cột quyền. Các mã `DEVICE_MANAGE`, `DEVICE_STATUS_VIEW`, `CASH_COLLECT`, `APPEAL_REVIEW`, `SLOT_OVERRIDE`, `EMERGENCY_GATE_RELEASE`, `VIOLATION_REVIEW` chỉ còn là lịch sử thiết kế; API tạo Operator hiện từ chối field `permissions` và không endpoint nào đọc một mảng quyền từ bảng này.

### 10.4 Constraints & Indexes

| Tên / Index | Định nghĩa / Cột | Ý nghĩa |
|---|---|---|
| `FK_operator_grants_accounts` | `REFERENCES accounts(id) ON DELETE CASCADE` | Xóa account thì xóa grants |
| `FK_operator_grants_creator` | `REFERENCES users(id) ON DELETE RESTRICT` | Không cho xóa user nếu vẫn còn grant do user đó tạo |
| `idx_operator_grants_creator` | `created_by` | Tra cứu tất cả grants do một Owner cụ thể tạo ra |

Ba CHECK cũ của mảng quyền (`chk_operator_permissions_count`, `chk_operator_permissions_no_null`, `chk_operator_permissions_valid`) đã bị xóa cùng cột `permissions`.

---

## 10A. Bảng `user_access_audit_events` — Nhật ký thay đổi quyền truy cập của Admin

### 10A.1 Mục đích nghiệp vụ

Ghi lại **mọi thay đổi quyền truy cập do Admin thực hiện** trên một User hoặc một Account (SPARK-237). Bảng là nguồn audit cục bộ trong UserDb và cũng là bản ghi định danh cho projection sang Notification & Audit. Mỗi bản ghi lưu actor, target, hành động, trạng thái trước/sau, lý do bắt buộc, correlation và số session bị thu hồi. Bảng chỉ được ghi trong cùng transaction với thay đổi trạng thái, không cập nhật hay xóa bởi nghiệp vụ thông thường.

### 10A.2 Traceability Mapping

| Mã yêu cầu | Loại | Nội dung liên quan |
|---|---|---|
| **FR-AUTH-06** | C | Kiểm tra current Admin access và ghi audit cho mỗi thay đổi quyền |
| **US-A01** | US | Admin quản lý tài khoản người dùng |
| **DEC-ADM-01/05** | — | Lock và disable là hai restriction riêng; re-enable bắt buộc lý do |

### 10A.3 Bảng thuộc tính chi tiết

| Tên Cột | Kiểu & Ràng buộc | Ý nghĩa nghiệp vụ | Nguồn gốc dữ liệu / Cách sinh | Mapping SRS |
|---|---|---|---|---|
| `event_id` | `UUID PK` | Định danh sự kiện audit; dùng làm `MessageId` cho `AuditProjectionEvent` để chống trùng | Application sinh khi commit | FR-AUTH-06 |
| `actor_user_id` | `UUID NOT NULL` | Admin đã thực hiện thay đổi; FK `users(id)` `ON DELETE RESTRICT` | Từ current actor của request | FR-AUTH-06 |
| `actor_role` | `VARCHAR(50) NOT NULL` | Role của actor tại thời điểm thay đổi | Từ current access context | FR-AUTH-06 |
| `target_user_id` | `UUID NOT NULL` | User bị thay đổi; FK `users(id)` `ON DELETE RESTRICT` | Từ route `{id}` | FR-AUTH-06 |
| `target_account_id` | `UUID NULL` | Account bị thay đổi khi scope là `ACCOUNT`; `NULL` với thao tác cấp User | Từ route `{accountId}` | FR-AUTH-06 |
| `scope` | `VARCHAR(20) NOT NULL` | `USER` hoặc `ACCOUNT` | Suy ra từ action | FR-AUTH-06 |
| `action` | `VARCHAR(30) NOT NULL` | Một trong sáu hành động: `LOCK_USER`, `UNLOCK_USER`, `DISABLE_USER`, `RE_ENABLE_USER`, `DISABLE_ACCOUNT`, `RE_ENABLE_ACCOUNT` | Từ request `action` | FR-AUTH-06 |
| `prior_state` | `JSONB NOT NULL` | Snapshot trạng thái liên quan trước thay đổi | Application chụp trong transaction | FR-AUTH-06 |
| `resulting_state` | `JSONB NOT NULL` | Snapshot sau thay đổi | Application chụp trong transaction | FR-AUTH-06 |
| `reason` | `VARCHAR(500) NOT NULL` | Lý do bắt buộc, đã trim, không rỗng | Từ request `reason` | FR-AUTH-06 |
| `idempotency_key` | `VARCHAR(128) NULL` | Khóa idempotency của request, nếu có | Header `Idempotency-Key` hoặc body | FR-AUTH-06 |
| `request_fingerprint` | `VARCHAR(128) NULL` | SHA-256 của `scope|userId|accountId|action|reason` để so khớp replay | Application tính | FR-AUTH-06 |
| `correlation_id` | `VARCHAR(128) NULL` | Correlation cho tracing và projection | Từ request/context | — |
| `revoked_session_count` | `INT NOT NULL DEFAULT 0` | Số session bị thu hồi bởi thay đổi này | Application đếm sau khi revoke | FR-AUTH-06 |
| `occurred_at` | `TIMESTAMPTZ NOT NULL DEFAULT now()` | Thời điểm sự kiện | Database/Application | §4.3 (Audit) |

### 10A.4 Constraints & Indexes

| Tên / Index | Định nghĩa / Cột | Ý nghĩa |
|---|---|---|
| `fk_user_access_audit_target_account` | `FOREIGN KEY (target_account_id, target_user_id) REFERENCES accounts(id, user_id) ON DELETE RESTRICT` | Account đích phải thuộc đúng User đích |
| `chk_user_access_audit_scope_target` | `CHECK ((scope = 'USER' AND target_account_id IS NULL) OR (scope = 'ACCOUNT' AND target_account_id IS NOT NULL))` | Scope `ACCOUNT` bắt buộc có Account, scope `USER` thì không |
| `chk_user_access_audit_scope_action` | `CHECK ((scope = 'USER' AND action IN ('LOCK_USER','UNLOCK_USER','DISABLE_USER','RE_ENABLE_USER')) OR (scope = 'ACCOUNT' AND action IN ('DISABLE_ACCOUNT','RE_ENABLE_ACCOUNT')))` | Action phải khớp scope |
| `idx_user_access_audit_target_user` | `(target_user_id, occurred_at)` | Tra cứu lịch sử theo User |
| `idx_user_access_audit_target_account` | `(target_account_id, occurred_at) WHERE target_account_id IS NOT NULL` | Tra cứu lịch sử theo Account |
| `uq_user_access_audit_idempotency` | `UNIQUE (actor_user_id, idempotency_key) WHERE idempotency_key IS NOT NULL` | Một actor không tái sử dụng cùng khóa idempotency |

---

## 11. Bảng `auth_challenges` — Lưu mã xác thực (OTP/Link)

### 11.1 Mục đích nghiệp vụ

Lưu trữ các mã xác thực (như OTP qua SMS/Email) được hệ thống gửi cho người dùng để xác nhận danh tính hoặc thiết lập MFA. Bảng này quản lý vòng đời của một mã OTP, bao gồm thời hạn, số lần thử sai để chống brute-force.

### 11.2 Traceability Mapping

| Mã yêu cầu | Loại | Nội dung liên quan |
|---|---|---|
| **FR-AUTH-01** | C | Xác thực đa yếu tố và OTP |
| **§3.1.1** | — | OTP valid 5 phút, khóa sau 3 lần sai |

### 11.3 Bảng thuộc tính chi tiết

| Tên Cột | Kiểu & Ràng buộc | Ý nghĩa nghiệp vụ | Nguồn gốc dữ liệu / Cách sinh | Mapping SRS |
|---|---|---|---|---|
| `id` | `UUID PK` | Định danh phiên xác thực | Tự sinh bởi Application | — |
| `user_id` | `UUID NOT NULL` | FK đến users(id) | Application truyền xuống | FR-AUTH-01 |
| `purpose` | `TEXT NOT NULL` | Mục đích OTP (ví dụ: login, verify_email) | Application truyền xuống | — |
| `channel` | `TEXT NOT NULL` | Kênh gửi (sms, email) | Do người dùng chọn hoặc system quyết định | — |
| `destination` | `TEXT NOT NULL` | Địa chỉ gửi (số điện thoại, email) | Lấy từ profile người dùng | — |
| `code_hash` | `TEXT NOT NULL` | Mã OTP đã băm | System sinh random, băm trước khi lưu | §4.3 |
| `expires_at` | `TIMESTAMPTZ NOT NULL` | Thời gian hết hạn | `NOW() + 5 phút` | §3.1.1 |
| `resend_at` | `TIMESTAMPTZ NOT NULL` | Thời gian cho phép gửi lại | `NOW() + 1 phút` | — |
| `attempts` | `INT NOT NULL DEFAULT 0` | Số lần nhập sai | Tăng 1 mỗi lần sai | §3.1.1 |
| `locked_until` | `TIMESTAMPTZ NULL` | Thời gian khóa tạm thời | Set khi attempts = 3 | §3.1.1 |
| `consumed_at` | `TIMESTAMPTZ NULL` | Thời gian nhập thành công | Set khi OTP khớp | — |

### 11.4 Constraints & Indexes

| Tên / Index | Định nghĩa / Cột | Ý nghĩa |
|---|---|---|
| `FK_auth_challenges_users` | `REFERENCES users(id)` | Liên kết OTP với người dùng |
| `ix_auth_challenge_user` | `user_id, purpose` | Tìm phiên OTP của user nhanh chóng |

---

## 12. Bảng `workflow_deliveries` — Lịch sử gửi thông báo

### 12.1 Mục đích nghiệp vụ

Lưu vết (audit log) các tác vụ gửi tin nhắn, email chứa OTP. Đây là **application-level delivery workflow state** để theo dõi trạng thái gửi thành công/thất bại và retry khi Notification Provider gặp lỗi mạng.

Không đồng nhất bảng này với MassTransit transactional outbox. Durable broker publishing của SPARK-248 dùng các bảng framework `"OutboxState"` / `"OutboxMessage"` (và `"InboxState"` được MassTransit mapping vào model); xem §13. `workflow_deliveries` giữ semantics nghiệp vụ/delivery riêng của User & Access.

D10 target: preserve committed account/application/review/provisioning results when delivery fails. Retry delivery without rerunning those mutations; `sent` is not proof of delivered. DB33 tracks delivery receipts/attempts and approval-with-modifications messaging.

### 12.2 Traceability Mapping

| Mã yêu cầu | Loại | Nội dung liên quan |
|---|---|---|
| **§2.10.4** | — | Hỗ trợ Transactional Outbox pattern và Reliable messaging |

### 12.3 Bảng thuộc tính chi tiết

| Tên Cột | Kiểu & Ràng buộc | Ý nghĩa nghiệp vụ | Nguồn gốc dữ liệu / Cách sinh | Mapping SRS |
|---|---|---|---|---|
| `id` | `UUID PK` | Định danh giao dịch gửi tin | Tự sinh | — |
| `user_id` | `UUID NOT NULL` | Người nhận tin | FK đến users(id) | — |
| `actor_id` | `UUID NOT NULL` | Người thực hiện hành động | FK đến users(id) | — |
| `kind` | `TEXT NOT NULL` | Loại thông báo (otp_email, otp_sms) | Application truyền xuống | — |
| `protected_payload` | `TEXT NOT NULL` | Nội dung gửi (đã mã hóa bảo mật) | Application sinh ra | — |
| `status` | `TEXT NOT NULL DEFAULT 'pending'` | Trạng thái | Workflow engine cập nhật | — |
| `attempts` | `INT NOT NULL DEFAULT 0` | Số lần thử gửi | Workflow engine cập nhật | — |
| `created_at` | `TIMESTAMPTZ NOT NULL` | Thời điểm tạo lệnh gửi | Tự sinh | — |
| `sent_at` | `TIMESTAMPTZ NULL` | Thời điểm gửi thành công | Cập nhật khi status = sent | — |
| `retry_at` | `TIMESTAMPTZ NULL` | Lịch hẹn gửi lại nếu failed | Tính toán bởi backoff logic | — |
| `expires_at` | `TIMESTAMPTZ NULL` | Thời điểm lệnh gửi bị hủy | — | — |
| `challenge_id` | `UUID NULL` | FK đến auth_challenges(id) | Liên kết lệnh gửi này phục vụ phiên OTP nào | — |

### 12.4 Constraints & Indexes

| Tên / Index | Định nghĩa / Cột | Ý nghĩa |
|---|---|---|
| `FK_workflow_deliveries_users` | `REFERENCES users(id)` | Liên kết lịch sử với người dùng |
| `FK_workflow_deliveries_actor` | `REFERENCES users(id)` | Liên kết lịch sử với người thực hiện |
| `FK_workflow_deliveries_challenge` | `REFERENCES auth_challenges(id)` | Khóa ngoại tới auth_challenges |
| `chk_status_valid` | `CHECK(status IN ('pending','failed','sent','cancelled'))` | Giới hạn trạng thái hợp lệ |
| `ix_workflow_delivery_due` | `status, retry_at` | Truy vấn nhanh các lệnh cần gửi lại |

---

## 13. MassTransit durable messaging persistence — RabbitMQ transactional outbox/inbox

### 13.1 Mục đích và ownership

SPARK-248 dùng **MassTransit Entity Framework transactional outbox** trên PostgreSQL để làm bền vững message trước khi relay sang RabbitMQ. `AppDbContext.OnModelCreating` đăng ký `AddTransactionalOutboxEntities()`, còn runtime đăng ký `AddEntityFrameworkOutbox<AppDbContext>()`, `UsePostgres()` và `UseBusOutbox(...)`.

Ba bảng framework được tạo trực tiếp trong current base `01-user-access-service-db.sql` với **quoted PascalCase names**:

- `"InboxState"`
- `"OutboxState"`
- `"OutboxMessage"`

Đây là **transport/framework persistence**, không phải business entity để controller/Application query trực tiếp. MassTransit sở hữu schema semantics và lifecycle của các hàng này. User & Access chỉ tương tác qua publish/send abstraction và transaction/DbContext đã được cấu hình.

`ProfileOutboxRegistration` đặt `QueryDelay = 1 second` và dùng `Messaging:OutboxDeliveryEnabled` để có thể giữ producer delivery service disabled cho tới khi durable RabbitMQ topology được provision/verify. Khi `Messaging:Enabled` bật, access-event consumer chạy với EF inbox/outbox middleware trên cùng `AppDbContext`; consumer state không phải projection authority. Việc tắt producer delivery service không biến các message đã commit thành “đã publish”; trạng thái database và broker delivery phải được phân biệt.

The versioned `OperatorAccessChanged` contract carries `EventId`, `SchemaVersion`, `AggregateId`, `AggregateVersion`, `OccurredAt`, `OperationId`, `ActorId`, `TenantIds` and `Status`. Its EF Bus Outbox write commits with the originating UserDb mutation. The consumer sends only a SignalR invalidation hint; clients reload authoritative state and never use this event as an authorization decision. The retained endpoint is `smartpark-user-access-projection-v1`; MassTransit EF inbox state provides message/consumer deduplication.

RabbitMQ topology là concern riêng với PostgreSQL persistence. Script provisioning profile-audit hiện cấu hình durable fanout exchange `smartpark.user-access.user-profile-name-changed.v1`, durable queue `smartpark.notification-audit.user-profile-name-changed.v1`, và binding tương ứng; các exchange/queue này **không phải database tables**.

### 13.2 Quan hệ với `workflow_deliveries`

| Concern | Storage | Owner / semantics |
|---|---|---|
| OTP/email/SMS delivery workflow | `workflow_deliveries` | User & Access application workflow; status/retry của một delivery nghiệp vụ |
| Durable publish transaction | `"OutboxState"`, `"OutboxMessage"` | MassTransit EF outbox; persist message cùng transaction trước broker relay |
| Consumer deduplication/inbox framework state | `"InboxState"` | MassTransit framework state keyed theo message + consumer |
| Broker transport | RabbitMQ exchange / queue / binding | Runtime transport topology; không nằm trong PostgreSQL |

Không dùng `workflow_deliveries` thay cho MassTransit outbox và không dùng MassTransit framework tables để biểu diễn trạng thái nghiệp vụ OTP/notification.

### 13.3 Bảng `"InboxState"` — MassTransit consumer inbox state

Current DDL materializes `"InboxState"` for the enabled access-event consumer's MassTransit EF inbox as well as the framework model.

| Tên Cột | Kiểu & Ràng buộc | Ý nghĩa framework |
|---|---|---|
| `"Id"` | `BIGINT GENERATED BY DEFAULT AS IDENTITY`, PK | Surrogate row identity do MassTransit mapping dùng |
| `"MessageId"` | `UUID NOT NULL` | Message identity |
| `"ConsumerId"` | `UUID NOT NULL` | Consumer identity |
| `"LockId"` | `UUID NOT NULL` | Coordination/locking identity |
| `"RowVersion"` | `BYTEA NULL` | Optimistic concurrency/version token |
| `"Received"` | `TIMESTAMPTZ NOT NULL` | Thời điểm framework nhận message |
| `"ReceiveCount"` | `INTEGER NOT NULL` | Số lần nhận/xử lý theo framework |
| `"ExpirationTime"` | `TIMESTAMPTZ NULL` | Thời điểm inbox state có thể hết hạn |
| `"Consumed"` | `TIMESTAMPTZ NULL` | Thời điểm consumer hoàn tất consume |
| `"Delivered"` | `TIMESTAMPTZ NULL` | Thời điểm các message phát sinh từ inbox flow đã được delivery |
| `"LastSequenceNumber"` | `BIGINT NULL` | Sequence cuối đã xử lý/delivery |

**Constraints / indexes**

| Tên | Định nghĩa | Mục đích |
|---|---|---|
| `"PK_InboxState"` | PK (`"Id"`) | Primary key |
| `"AK_InboxState_MessageId_ConsumerId"` | UNIQUE (`"MessageId"`, `"ConsumerId"`) | Một inbox state cho một message/consumer pair |
| `"IX_InboxState_Delivered"` | INDEX (`"Delivered"`) | Hỗ trợ framework tìm trạng thái delivery |

### 13.4 Bảng `"OutboxState"` — MassTransit bus-outbox state

Theo current SPARK-248, UserService dùng **Bus Outbox**. `"OutboxState"` giữ trạng thái batch/outbox cần cho relay/coordination của MassTransit.

| Tên Cột | Kiểu & Ràng buộc | Ý nghĩa framework |
|---|---|---|
| `"OutboxId"` | `UUID NOT NULL`, PK | Identity của outbox transaction/batch |
| `"LockId"` | `UUID NOT NULL` | Coordination/locking identity |
| `"RowVersion"` | `BYTEA NULL` | Optimistic concurrency/version token |
| `"Created"` | `TIMESTAMPTZ NOT NULL` | Thời điểm outbox state được tạo |
| `"Delivered"` | `TIMESTAMPTZ NULL` | Thời điểm outbox đã được relay hoàn tất |
| `"LastSequenceNumber"` | `BIGINT NULL` | Sequence cuối thuộc outbox đã được delivery |

**Constraints / indexes**

| Tên | Định nghĩa | Mục đích |
|---|---|---|
| `"PK_OutboxState"` | PK (`"OutboxId"`) | Primary key |
| `"IX_OutboxState_Created"` | INDEX (`"Created"`) | Hỗ trợ framework scan/order outbox state |

### 13.5 Bảng `"OutboxMessage"` — Durable serialized broker message

Lưu envelope/message đã serialize để MassTransit relay sang RabbitMQ sau khi transaction database commit thành công. Không chỉnh sửa `Body`, headers, address hoặc delivery columns bằng application SQL.

| Tên Cột | Kiểu & Ràng buộc | Ý nghĩa framework |
|---|---|---|
| `"SequenceNumber"` | `BIGINT GENERATED BY DEFAULT AS IDENTITY`, PK | Thứ tự message bền vững trong outbox |
| `"EnqueueTime"` | `TIMESTAMPTZ NULL` | Thời điểm dự kiến/enqueue theo framework |
| `"SentTime"` | `TIMESTAMPTZ NOT NULL` | Thời điểm message envelope được tạo/sent logically |
| `"Headers"` | `TEXT NULL` | Serialized transport headers |
| `"Properties"` | `TEXT NULL` | Serialized transport properties |
| `"InboxMessageId"` | `UUID NULL` | Optional FK component tới `"InboxState"` |
| `"InboxConsumerId"` | `UUID NULL` | Optional FK component tới `"InboxState"` |
| `"OutboxId"` | `UUID NULL` | Optional FK tới `"OutboxState"` |
| `"MessageId"` | `UUID NOT NULL` | Message identity |
| `"ContentType"` | `VARCHAR(256) NOT NULL` | Serialized body content type |
| `"MessageType"` | `TEXT NOT NULL` | MassTransit message type metadata |
| `"Body"` | `TEXT NOT NULL` | Serialized message envelope/body |
| `"ConversationId"` | `UUID NULL` | Conversation correlation metadata |
| `"CorrelationId"` | `UUID NULL` | Business/transport correlation metadata |
| `"InitiatorId"` | `UUID NULL` | Initiating message identity |
| `"RequestId"` | `UUID NULL` | Request/response correlation identity |
| `"SourceAddress"` | `VARCHAR(256) NULL` | Source endpoint address |
| `"DestinationAddress"` | `VARCHAR(256) NULL` | Destination/exchange address |
| `"ResponseAddress"` | `VARCHAR(256) NULL` | Response endpoint address |
| `"FaultAddress"` | `VARCHAR(256) NULL` | Fault endpoint address |
| `"ExpirationTime"` | `TIMESTAMPTZ NULL` | Message expiration metadata |

**Constraints / indexes**

| Tên | Định nghĩa | Mục đích |
|---|---|---|
| `"PK_OutboxMessage"` | PK (`"SequenceNumber"`) | Primary key / durable ordering |
| `"FK_OutboxMessage_InboxState_InboxMessageId_InboxConsumerId"` | (`"InboxMessageId"`, `"InboxConsumerId"`) → `"InboxState"` (`"MessageId"`, `"ConsumerId"`) | Liên kết message phát sinh từ inbox-consume flow khi applicable |
| `"FK_OutboxMessage_OutboxState_OutboxId"` | `"OutboxId"` → `"OutboxState"."OutboxId"` | Liên kết message với bus-outbox state |
| `"IX_OutboxMessage_EnqueueTime"` | INDEX (`"EnqueueTime"`) | Framework delivery scheduling |
| `"IX_OutboxMessage_ExpirationTime"` | INDEX (`"ExpirationTime"`) | Framework expiration lookup |
| `"IX_OutboxMessage_InboxMessageId_InboxConsumerId_SequenceNumber"` | UNIQUE (`"InboxMessageId"`, `"InboxConsumerId"`, `"SequenceNumber"`) | Stable per-inbox message ordering/identity |
| `"IX_OutboxMessage_OutboxId_SequenceNumber"` | UNIQUE (`"OutboxId"`, `"SequenceNumber"`) | Stable per-outbox message ordering/identity |

### 13.6 Transactional durability flow

```text
Application mutation
        │
        ├─ business/UserDb changes
        │
        └─ MassTransit publish/send captured by Bus Outbox
                  ↓
        same PostgreSQL transaction commits
                  ↓
          "OutboxState" / "OutboxMessage"
                  ↓
      MassTransit delivery service (when enabled)
                  ↓
             RabbitMQ durable topology
                  ↓
        downstream consumer/service
```

Key invariants:

- Database commit and durable outbox persistence are coordinated through the configured EF outbox; application code must not implement a second hand-written RabbitMQ publish-after-commit path for the same event.
- A committed `"OutboxMessage"` is evidence that the message is durably pending/recorded in UserDb, **not** by itself proof that RabbitMQ or a downstream consumer has processed it.
- `"Delivered"` is framework transport state; do not reinterpret it as business acceptance.
- UserService publishes versioned access-change events and consumes them only to send realtime invalidation hints. The event consumer does not own an authoritative access projection.
- Keep quoted table/column casing exact. These framework mappings intentionally do not follow the snake_case convention used by User & Access business tables.
- Do not hand-edit framework rows or redefine their schema independently of the MassTransit version/model configuration.

---

## 14. Bảng `mfa_credentials` — Cấu hình bảo mật 2 lớp

### 14.1 Mục đích nghiệp vụ

Lưu trữ cấu hình MFA (Multi-Factor Authentication) của người dùng, đặc biệt là mã khóa bí mật TOTP (Time-based One-Time Password) để sinh mã qua ứng dụng Authenticator.

### 14.2 Traceability Mapping

| Mã yêu cầu | Loại | Nội dung liên quan |
|---|---|---|
| **FR-AUTH-01** | C | Xác thực đa yếu tố |
| **§3.1.4** | — | Multi-factor authentication (MFA) dùng TOTP |

### 14.3 Bảng thuộc tính chi tiết

| Tên Cột | Kiểu & Ràng buộc | Ý nghĩa nghiệp vụ | Nguồn gốc dữ liệu / Cách sinh | Mapping SRS |
|---|---|---|---|---|
| `user_id` | `UUID PK` | Người dùng sở hữu cấu hình MFA | Khóa chính đồng thời là FK tới users | FR-AUTH-01 |
| `protected_secret` | `TEXT NOT NULL` | Khóa bí mật TOTP, đã được mã hóa | Sinh random tại Application và mã hóa | §3.1.4 |
| `enabled` | `BOOL NOT NULL DEFAULT FALSE` | MFA có đang bật không | Cập nhật khi user verify thành công code đầu tiên | — |
| `last_step` | `BIGINT NOT NULL DEFAULT -1` | Timestamp của mã TOTP cuối cùng đã dùng (ngừa replay) | Application cập nhật | — |
| `attempts` | `INT NOT NULL DEFAULT 0` | Số lần nhập sai mã TOTP | Tăng 1 khi sai | — |
| `locked_until` | `TIMESTAMPTZ NULL` | Khóa tạm thời nếu nhập sai nhiều lần | Tính toán bởi Application | — |

### 14.4 Constraints & Indexes

| Tên / Index | Định nghĩa / Cột | Ý nghĩa |
|---|---|---|
| `FK_mfa_credentials_users` | `REFERENCES users(id)` | Ràng buộc 1-1 với user |

---

## 15. Tóm tắt quan hệ giữa các bảng

```text
users (1) ──── (N) accounts
users (1) ──── (0..1) driver_registrations
users (1) ──── (0..1) owner_applications
users (1) ──── (N) user_refresh_tokens
users (1) ──── (N) auth_challenges
users (1) ──── (0..1) mfa_credentials

tenants (1) ──── (0..N) accounts  [tenant_id FK nội bộ]
tenants (1) ──── (0..N) owner_applications  [tenant_id FK nội bộ]

system_terms_and_conditions (1) ──── (0..N) owner_applications  [terms_id]

accounts (N) ──── (1) roles  [role_code → code, NOT NULL, ON DELETE RESTRICT]
accounts (1) ──── (N) vehicles  [account_id trong vehicles]
accounts (1) ──── (0..1) operator_grants

users (1) ──── (N) user_access_audit_events  [actor_user_id, target_user_id]
accounts (1) ──── (0..N) user_access_audit_events  [(target_account_id, target_user_id) composite FK]

operator_grants.created_by ──── users.id  [audit FK]
owner_applications.reviewed_by ──── users.id [audit FK]

MassTransit framework persistence:
"InboxState" ("MessageId","ConsumerId") ──── (0..N) "OutboxMessage" [optional composite FK]
"OutboxState" ("OutboxId") ──────────────── (0..N) "OutboxMessage" [optional FK]
```

---

## 16. Tóm tắt Cross-service References

| Cột | Bảng | Trỏ đến Service | Cơ chế đồng bộ |
|---|---|---|---|
| `site_id` | `accounts` | Facility & Visualization (`FacilityDb.parking_sites.id`) | Logical ID phạm vi gán Operator; đồng bộ trạng thái qua RabbitMQ |
| `site_id` | `owner_applications` | Facility & Visualization (`FacilityDb.parking_sites.id`) | Logical site ID; review/provisioning/activation/opening must be separately represented (DB27) |
| `normalized_plate` | `vehicles` | Operations, IoT & Recognition | RabbitMQ event `VehicleRegistered` / `VehiclePlateUpdated`; consumer cache plate |
| `account_id` | `vehicles` | Operations, Payment & Pricing | Logical ID; consumer services gọi User & Access API để resolve thông tin đầy đủ khi cần |

**Messaging durability note:** RabbitMQ integration events are not cross-service database references. UserDb persists MassTransit transport state locally in `"OutboxState"` / `"OutboxMessage"` (plus framework `"InboxState"` mapping), then the configured delivery service relays to RabbitMQ. Consumer services own their own persistence and idempotency; no physical FK is introduced across service databases.

---

## 17. Extensions PostgreSQL sử dụng

| Extension | Lý do sử dụng |
|---|---|
| `uuid-ossp` | Cung cấp hàm `uuid_generate_v4()` để sinh UUID v4 làm primary key |

## SPARK-243 canonical schema and persistence boundary

The only SQL file changed for this feature is `scripts/database/microservices/01-user-access-service-db.sql`. It declares the final columns, tables, checks and indexes with `CREATE ... IF NOT EXISTS`. There is no vehicle upgrade script, overlay, `ADD COLUMN`, database vehicle function or revision trigger. Replaying on an already aligned schema is idempotent; `IF NOT EXISTS` does **not** reshape an older table or prove its definition matches. No existing/shared database is automatically updated, reset or repaired.

Explicit user-approved exceptions are limited to: (1) the three circular media foreign keys added after both tables exist, guarded by the constraint catalogue; (2) the pre-existing `protect_auth_session_account_binding` function/trigger, preventing a persisted session from being moved to another User or Account even by non-EF writers; and (3) the idempotent fixed role catalogue seed. The Account ownership alternate key and all noncircular constraints are declared inside their CREATE TABLE statements.

`vehicles.id` remains stable. `vehicle_registration_claims` is UserService-owned, with Account and media FKs and one open row per `(account_id, normalized_plate)`. `media_assets.registration_claim_id` is distinct from the upload-worker lease `claim_id` and `vehicle_id`. Pending images cannot become active vehicle attachments. Reads validate the exact claimant Account and asset reference.

Vehicle binding revision is a mapped optimistic concurrency property. `UnitOfWork.SaveChangesAsync` advances it when tracked Account/normalized plate/category/removal fields change, preserving it for image/raw-format changes. All future binding writers must use repositories and this UoW; direct SQL/ExecuteUpdate bypasses revision maintenance and is not a supported binding-write path. Driver identity-changing edits remain disabled until Operations dependency coordination exists. No distributed booking lock is implied by the revision.

Registration handlers coordinate the active-plate invariant through the vehicle repository and a short UoW transaction. The repository owns parameterized PostgreSQL locking/targeted INSERT; it never commits. Claims and photo association commit atomically before the API returns a conflict. Domain owns supported identity and narrow metadata mutations. The schema retains global active-plate uniqueness, including live null-owner rows; historical-only ownership remains blocked for reconciliation.

For deployment use a newly provisioned or independently confirmed aligned schema, and follow the [checklist](../../../04-testing/reports/SPARK-243-deployment-checklist.md). Do not apply archival `05.8` or the now-removed prototype overlay. Existing installations with older columns or the prototype vehicle trigger require an explicitly reviewed owner-led transition; this task does not provide or authorize that transition.
