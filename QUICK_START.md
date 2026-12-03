# Quick start — SmartParking

**3 December 2026 · SPARK-272 configuration cutover.** Discovery and reservation run with the normal application services. Configure the existing Operations signing key, its matching Facility/Payment public key, User JWT/JWKS trust and the three restricted reservation broker identities. Bind the durable audit queues before starting the services. The Development Compose network uses the explicit local HTTP transport settings. Use HTTPS outside Development.

Run `.\setup.ps1` to prepare the normal database and broker project. Configure broker permissions and durable bindings. For an authorized MVP seed, follow the seed guide to bootstrap the Admin, verify policy history, build the seed dependencies and disconnect other database clients. Use PowerShell 7.6 for `pwsh -NoProfile -File .\scripts\seed-mvp-data.ps1 -Preview` and then `pwsh -NoProfile -File .\scripts\seed-mvp-data.ps1`. Start the application with `.\scripts\run-app-service.ps1 -Service All`.

Hướng dẫn onboarding cho dev mới. Làm theo thứ tự: **Prerequisites → First-time Setup → Run Application → Verify Setup**. Các phần **Optional Features**, **Troubleshooting**, **Advanced Options** có thể bỏ qua ở lần chạy đầu.

> Đã có checkout cũ và vừa `git pull` về branch mới? Đọc [mục 8](#8-pull-branch-mới--cập-nhật-image-service-và-schema-db) trước khi test — Docker không tự cập nhật image và DB volume không tự nhận SQL mới.

> Chạy PowerShell ngay tại root của checkout; mọi lệnh trong file không phụ thuộc đường dẫn máy cá nhân. `setup.ps1` được lưu trong Git — không cần xin script từ kênh nội bộ.

## TL;DR happy path

```powershell
git branch --show-current          # xác nhận đang ở branch làm việc
.\setup.ps1                        # dựng DB + cấu hình credential + SonarQube
# Assistant local tự chuẩn bị JWT/TLS/keyring mới hoặc giữ khóa ký đã cấu hình.
.\scripts\run-app-service.ps1 -Service All   # chạy 6 container app (BE + FE)
# Mở http://localhost:5173
```

```powershell
# Đã có checkout cũ, vừa pull branch mới về:
.\setup.ps1 -SkipRestore                     # kiểm tra schema volume hiện có + đồng bộ user-secrets
.\scripts\run-app-service.ps1 -Service All   # build lại image từ code vừa pull rồi recreate container
```

Chi tiết từng bước và cách xử lý lỗi nằm ở các mục bên dưới.

Tester chatbot đọc [hướng dẫn setup và test theo role](docs/04-testing/assistant-handoff-testing.md): có initializer local dùng đường dẫn root-relative và hai nhánh máy mới/máy đã chạy hệ thống.

Assistant và các cờ Guest/Chat/read mặc định bật trong cấu hình mới. Repo có sẵn knowledge 0.4.1 cho Docker local/QA. Chạy setup và runner `All`; setup tự thêm biến Assistant còn thiếu, mặc định pipeline `llm` và chuẩn bị JWT/TLS/keyring cho máy mới. Admin thêm API và **Test → Enable** như hiện tại. Cấu hình đã có (kể cả `legacy`/`false`) được giữ. Setup hoàn tất history index cho dữ liệu Assistant còn nguyên trạng; DB đã dùng cần backup/nâng cấp riêng. Các lựa chọn `false`, credential và setting đã có được giữ. Xem lệnh cụ thể và phụ thuộc User/Operations/discovery trong [hướng dẫn Assistant Docker](LOCAL-SETUP.md#ai-chatbot-bằng-docker).

## 1. Prerequisites

Checklist trước khi setup:

- [ ] **Windows PowerShell 5.1+** — script hỗ trợ 5.1, không cần PowerShell 7.
- [ ] **.NET SDK 10** — `dotnet --version` phải trả major 10.
- [ ] **Docker Desktop đang chạy** và Docker Compose hỗ trợ `up --wait` (Compose v2.17+).
- [ ] **Node.js + npm** nếu chạy frontend trực tiếp trên host (FE dùng Vite 8). Docker app stack dùng Node 22 trong image, không cần cài Node trên host.
- [ ] **Git** và checkout đúng branch: `git branch --show-current`.
- [ ] **Port đang rảnh** (xem bảng đầy đủ ở [mục 7](#7-advanced-options)):
  - API: `5035`, `5045`, `5055`, `5065`, `5068` · FE: `5173` · SonarQube: `9000`
  - DB: `5441`–`5446` · AI (tùy chọn): `5001`, `5002`

### Thuật ngữ nhanh cho người mới

| Thuật ngữ | Nghĩa ngắn gọn |
| --- | --- |
| **Service key** | Khóa chia sẻ giữa các service khi gọi nội bộ; phải dài **ít nhất 32 ký tự** (`SMARTPARK_SERVICE_KEY`). |
| **user-secrets** | Kho secret của .NET dùng khi chạy API trực tiếp từ Visual Studio/`dotnet run`. `setup.ps1` đồng bộ từ `.env` ở bước `[5/7]`. |
| **Runner** | Script chạy một API với biến môi trường nạp từ `.env` (ví dụ `scripts/run-schema-service.ps1`), không phụ thuộc user-secrets. |
| **Schema volume** | Named volume Docker giữ dữ liệu 6 PostgreSQL DB. Xóa volume = mất dữ liệu dev. |
| **Seed** | Tạo dữ liệu mẫu (site/operator/capacity) theo kiểu idempotent — chạy lại không nhân bản dữ liệu. |
| **`smartpark-schema_default`** | External Docker network do stack DB tạo; Docker app stack dùng lại network này. |

## 2. First-time Setup

```powershell
.\setup.ps1
```

`setup.ps1` chạy 7 bước, in mốc `[n/7]` trước mỗi bước:

| Bước | Việc được làm |
| --- | --- |
| `[1/7]` | Kiểm tra prerequisites (.NET SDK 10) và đọc `.env`. |
| `[2/7]` | Dùng lại credential đã có, chỉ sinh giá trị còn thiếu. |
| `[3/7]` | Validate service key (≥32 ký tự), policy password (8–15 ký tự, đủ hoa/thường/số/ký tự đặc biệt) và 6 port DB. |
| `[4/7]` | Dựng 6 DB `user`, `facility`, `operations`, `payment`, `notification`, `iot`, probe authentication, áp migration. |
| `[5/7]` | Đồng bộ user-secrets cho User/Facility/Operation/Payment theo `.env`. |
| `[6/7]` | Chuẩn bị `FE/.env`, MapTiler, AI endpoints; khởi động SonarQube (mặc định). |
| `[7/7]` | `dotnet restore`. |

Mặc định `CredentialMode = Local`: credential trong `.env`/user-secrets được **dùng lại**, chỉ sinh khi thiếu. Setup kết thúc bằng dòng `Setup complete...` khi mọi bước pass.

### Xử lý prompt `.env` và cảnh báo ghi đè

Nếu `.env` đã tồn tại, setup hỏi `[O]verwrite / [K]eep / [A]bort` (**Enter = Keep**).

> **CẢNH BÁO — ghi đè cấu hình:** chọn `O` sẽ backup `.env` hiện tại ra `.env.bak` rồi **sinh lại `.env` từ `.env.example`**. Password/key đang dùng có thể bị thay; chỉ chọn `O` khi chấp nhận cấu hình lại. Prompt bị bỏ qua khi chạy `-NonInteractive` (tự động Keep).

> **CẢNH BÁO — mất dữ liệu:** **không chạy `-RecreateDb` ở lần setup đầu.** Flag này xóa schema volume và init lại 6 DB, làm mất toàn bộ dữ liệu dev. Chi tiết khi nào cần dùng ở [mục 7](#7-advanced-options).

Không commit `.env`, file Team credential, user-secrets hoặc thư mục workflow keys.

### Signing key ổn định trước khi chạy shared JWT

Template mới khai báo `SMARTPARK_JWT_ISSUER`, `SMARTPARK_JWT_AUDIENCE`, `SMARTPARK_JWT_KEY_ID`, `SMARTPARK_JWT_PRIVATE_KEY_PEM_BASE64` và `SMARTPARK_JWT_JWKS_PATH`. Tạo RSA key riêng (3072 bit khuyến nghị), tự điền Base64 của toàn bộ PEM vào ignored `.env`, rồi đồng bộ bằng `./setup.ps1 -SkipDatabase -SkipRestore`. Hướng dẫn PowerShell không in key và migration PEM cũ ở [LOCAL-SETUP §5.5](LOCAL-SETUP.md#55-jwt-ổn-định-và-jwks-spark-327). Base64 không phải encryption. **Không cần recreate DB.**

`.env` đã có không được tự merge key mới: tự thêm các dòng cần thiết. Có `KeyId` nhưng key thiếu/placeholder/sai khiến UserService fail startup, kể cả Development. Chỉ standalone Development không có cả key lẫn KeyId mới dùng ephemeral key; restart làm JWT cũ mất hiệu lực. Private key chỉ tới UserService; các consumer chỉ nhận issuer/audience/JWKS URI và chưa có JWT middleware trong SPARK-327.

> Ghi chú: `setup.ps1` **không** tự chạy API/FE. Sau khi setup xong, chuyển sang [mục 3](#3-run-application).

### UserService → OperationService parking-history JWT (SPARK-241)

Driver parking-session history uses a dedicated RS256 service JWT (`SmartParking.UserService` issuer/subject/sender, `SmartParking.OperationService` audience, `parking-sessions:history:read` permission, 60-second lifetime). There is no `ParkingHistoryIntegration:Enabled` switch. Keep the existing Driver JWT settings and key ID unchanged; add `SMARTPARK_USER_OPERATIONS_PRIVATE_KEY_PATH` and `SMARTPARK_USER_OPERATIONS_PUBLIC_KEY_PATH` to an existing `.env` manually because setup does not merge template additions. These independent settings may point to the existing Driver RSA pair or to a separate pair. UserService owns the private key; OperationService receives only the matching public key.

Run `.\setup.ps1 -SkipDatabase -SkipRestore` to sync Visual Studio/direct `dotnet run` user-secrets, then restart User and Operation. For Docker, use `.\scripts\run-app-service.ps1 -Service User` and `.\scripts\run-app-service.ps1 -Service Operation`; the runner resolves paths from the repository root and mounts only the recipient's key read-only. Missing/invalid service-key configuration fails closed for history without making unrelated endpoints unavailable. Do not recreate databases for JWT configuration changes. See [LOCAL-SETUP §5.8](LOCAL-SETUP.md#58-userservice-to-operationservice-parking-history-jwt-spark-241) for same-pair/separate-pair examples, Base64 reuse and key derivation.

## 3. Run Application

Chọn **một** trong hai cách; không chạy đồng thời cả hai vì cùng dùng port `5035/5045/5055/5065/5068`.

### Cách A — Docker app stack (khuyến nghị cho onboarding)

Không cần IDE hay cài .NET/Node trên host sau lần build đầu. Compose project `smartpark-app` dùng external network `smartpark-schema_default` và DB hostname `user-db`/`facility-db`/`operations-db`/`payment-db`/`notification-db`.

```powershell
.\scripts\run-app-service.ps1 -Service User       # 1 service, mở CMD log riêng
.\scripts\run-app-service.ps1 -Service Facility
.\scripts\run-app-service.ps1 -Service Operation
.\scripts\run-app-service.ps1 -Service Payment
.\scripts\run-app-service.ps1 -Service Notification
.\scripts\run-app-service.ps1 -Service Frontend
.\scripts\run-app-service.ps1 -Service All        # cả 6 container
```

| Container | URL | Ghi chú |
| --- | --- | --- |
| `smartpark-app-user-service-1` | http://localhost:5035/health | Seed admin/owner/operator khi start |
| `smartpark-app-facility-service-1` | http://localhost:5045/health | Dùng `facility-db` |
| `smartpark-app-operation-service-1` | http://localhost:5055/health | Dùng `operations-db` |
| `smartpark-app-payment-service-1` | http://localhost:5065/health | Dùng `payment-db`; PayOS rỗng = sandbox emulation |
| `smartpark-app-notification-service-1` | http://localhost:5068/health | Dùng `notification-db` |
| `smartpark-app-frontend-1` | http://localhost:5173 | Vite dev + HMR, bind mount `FE/` |

> **Lưu ý chuyển tiếp v1.1 / Fix2FA:** Mã nguồn trên branch `Fix2FA` đã dùng `FacilityService` tại `src/Services/FacilityService/` (dùng `facility-db` trên port 5442) theo SRS v1.1 (quyết định V11-09). `OperationService` tại `src/Services/OperationService/` dùng `operations-db` trên port 5443 và triển khai luồng Parking Operations. Các port và contract API vẫn giữ nguyên tính tương thích.

- Lần đầu build 6 image (.NET 10 + Node 22) nên lâu; các lần sau dùng cache.
- Mặc định runner chạy `docker compose up -d --build`, nên mỗi lần start là **build lại image từ code hiện tại** — đây là cách đúng để lấy code mới sau khi pull (xem [mục 8](#8-pull-branch-mới--cập-nhật-image-service-và-schema-db)).
- `-NoBuild` bỏ qua bước build khi image đã có (**không** dùng ngay sau khi pull code mới); `-NoLogWindow` không mở cửa sổ CMD (dùng cho CI/automation).
- Có thể double-click `scripts\run-*-service.cmd` hoặc `scripts\run-all-apps.cmd`.
- Dừng stack (giữ nguyên volume): `.\scripts\stop-app-service.ps1 -Service All`.
- Log một service: `docker compose --project-name smartpark-app --env-file .env -f compose.app.yml logs --tail 200 <service>`.

### Cách B — Runner trên host (Visual Studio / `dotnet run`)

Mở 4 terminal PowerShell tại repo root, mỗi terminal chạy một API:

```powershell
.\scripts\run-schema-service.ps1 -Service User
# Terminal khác:
.\scripts\run-schema-service.ps1 -Service Facility
# Terminal khác:
.\scripts\run-schema-service.ps1 -Service Operation
# Terminal khác:
.\scripts\run-schema-service.ps1 -Service Payment
```

Runner nạp `.env` vào process (connection string, service key, credential admin/owner/operator), nên không cần user-secrets. Khi chạy trực tiếp từ Visual Studio, dùng user-secrets đã được `[5/7]` đồng bộ theo `.env`; nếu tự sửa secrets sau đó, chạy lại `.\setup.ps1` để đồng bộ lại.

Frontend chạy trên host:

```powershell
cd FE
npm install
npm run dev
```

Vite chạy mặc định tại http://localhost:5173.

**MapTiler:** điền `VITE_MAPTILER_API_KEY` trong root `.env` hoặc file Team. Setup chỉ bổ sung nếu key trong `FE/.env` còn trống; key FE đã có được giữ nguyên.

## 4. Verify Setup

Checklist xác nhận môi trường chạy đúng:

- [ ] **6 DB container healthy**

  ```powershell
  docker compose --project-name smartpark-schema --env-file .env -f compose.schema-integration.yml ps
  ```

- [ ] **5 API trả health 200**

  ```powershell
  Invoke-WebRequest http://localhost:5035/health -UseBasicParsing
  Invoke-WebRequest http://localhost:5045/health -UseBasicParsing
  Invoke-WebRequest http://localhost:5055/health -UseBasicParsing
  Invoke-WebRequest http://localhost:5065/health -UseBasicParsing
  Invoke-WebRequest http://localhost:5068/health -UseBasicParsing
  ```

- [ ] **FE mở được** tại http://localhost:5173.
- [ ] **JWKS public trả 200** tại `http://localhost:5035/.well-known/jwks.json` (đổi theo URL/path đã cấu hình). Không cần bearer token; chỉ trả public `kty/kid/use/alg/n/e`, không private key. Xem [cách kiểm tra](LOCAL-SETUP.md#55-jwt-ổn-định-và-jwks-spark-327).
- [ ] **Đăng nhập được tài khoản demo** (email lấy từ `.env`, password ở các biến tương ứng):

  | Tài khoản | Email | Password |
  | --- | --- | --- |
  | Admin | `admin@smartpark.local` (hoặc `SMARTPARK_ADMIN_EMAIL`) | `SMARTPARK_ADMIN_PASSWORD` |
  | Owner | `owner@smartpark.local` (`SMARTPARK_OWNER_EMAIL`) | `SMARTPARK_OWNER_PASSWORD` |
  | Operator | `operator@smartpark.local` (`SMARTPARK_OPERATOR_EMAIL`) | `SMARTPARK_OPERATOR_PASSWORD` |
  | Driver demo | `driver@gmail.com` | `Password@123` (tạo trong DataSeeder) |

- [ ] **Seed site demo** sau khi UserService đã chạy lần đầu:

  ```powershell
  .\scripts\seed-demo-site.ps1
  ```

  Script tạo `DEMO-HQ` (Floor 1, Zone A, 6 slot `CAR` + 2 slot `MOTORCYCLE`), gán operator vào site, cấp 5 quyền vận hành (`DEVICE_MANAGE`, `DEVICE_STATUS_VIEW`, `CASH_COLLECT`, `APPEAL_REVIEW`, `SLOT_OVERRIDE`) và cấu hình capacity. Chạy lại an toàn; script không in password. Nếu báo thiếu owner/operator, chạy `.\scripts\run-schema-service.ps1 -Service User` một lần rồi seed lại.

- [ ] **SonarQube** (mặc định setup tự dựng) mở được tại http://localhost:9000 — xem [mục 5.3](#53-sonarqube).

## 5. Optional Features

### 5.1 AI Camera (`-WithAiCamera`)

AI camera là tùy chọn riêng. **Không thêm flag thì không build/chạy gì thuộc AI.** Dùng khi cần REST API nhận diện (`ai-rest`) và luồng live (`ai-live`):

```powershell
.\setup.ps1 -WithAiCamera
```

- Kiểm tra 7 model file trong `src/Services/IoTService/python-ai/models` và network `smartpark-schema_default` **trước khi** gọi Docker cho AI.
- Dựng 2 container từ `compose.ai.yml` (project `smartpark-ai`): `ai-rest` tại http://localhost:5001, `ai-live` tại http://localhost:5002.
- Chỉ hợp lệ khi chạy full setup: cần schema DBs đang chạy (không dùng chung `-SkipDatabase`) và `SMARTPARK_DEV_PASSWORD` đã cấu hình trong `.env`.
- Lần build đầu ~5–10 phút (PyTorch CPU wheels + PaddleOCR warm-up) và tốn RAM; các lần sau dùng cache.

Setup **chỉ build khi cần**:

| Trạng thái | Hành vi |
| --- | --- |
| Image `smartpark-ai:local` chưa có | Build + `up -d --wait` |
| Image có, chưa có container | In playbook A–E, probe thư viện một lần, hỏi `[S] Start / [R] Rebuild / [C] Clean rebuild / [K] Skip AI / [A] Abort` (Enter = S). `-NonInteractive` mặc định Start, không tự rebuild |
| Image + container đã có | Bỏ qua build, chỉ `up -d --wait --no-build` |
| Container dùng image ID cũ | Cảnh báo, recreate bằng `--force-recreate --no-build`, **không** tự rebuild |
| Container unhealthy | Không tự rebuild, in log `--tail 200` và hướng dẫn |

- `-RebuildAi` (chỉ dùng cùng `-WithAiCamera`) buộc build lại **có cache** rồi start; dùng một mình sẽ throw.
- "Skip" chỉ bỏ build — setup vẫn gọi `up --no-build` để đảm bảo container chạy; chọn `K` mới bỏ toàn bộ AI.
- Kiểm tra nhanh:

  ```powershell
  docker compose -p smartpark-ai --env-file .env -f compose.ai.yml ps --all
  docker compose -p smartpark-ai --env-file .env -f compose.ai.yml logs --tail 200
  ```

### 5.2 Team credentials

Khi nhiều dev cần dùng chung credential, leader cung cấp **file credential riêng** (lưu ngoài repo):

```powershell
.\setup.ps1 -CredentialMode Team -TeamEnvPath '<file-env-riêng-của-team>'
```

- File Team bắt buộc có: `SMARTPARK_DEV_PASSWORD`, `SMARTPARK_SERVICE_KEY` (≥32 ký tự), `SMARTPARK_ADMIN_PASSWORD` (8–15 ký tự, đủ hoa/thường/số/ký tự đặc biệt).
- Có thể kèm: `SONAR_DB_PASSWORD`, `SMARTPARK_OWNER_PASSWORD`, `SMARTPARK_OPERATOR_PASSWORD`, `VITE_MAPTILER_API_KEY`, `SMARTPARK_SERVICE_USER_URL`, `SMARTPARK_SERVICE_PARKING_URL`, `SMARTPARK_SERVICE_RESERVATION_URL`, `SMARTPARK_SERVICE_PAYMENT_URL`.
- File Team **không thay thế** toàn bộ `.env`: port, SMTP và cấu hình riêng trên máy vẫn giữ nguyên.
- Setup dừng nếu credential Team khác cấu hình local đã có (`Team/local conflict`); cấu hình hiện tại được giữ nguyên, phải reconcile thủ công rồi chạy lại.
- Không commit file Team hoặc secret thật.

### 5.3 SonarQube

SonarQube tự khởi động cùng `.\setup.ps1`; bỏ qua bằng `-SkipSonarQube`. `-SkipDatabase` không khởi động container nhưng vẫn dựng credential.

- `SONAR_DB_PASSWORD` được sinh tự động khi thiếu và giữ nguyên giá trị đã cấu hình.
- UI mặc định: http://localhost:9000 — lần đầu đăng nhập `admin/admin` và đổi password trên UI.
- Compose Sonar riêng giữ dữ liệu trong named volumes; setup không tự tiếp quản container Sonar cũ.
- Pin `SONAR_IMAGE` theo version team duyệt nếu cần môi trường cố định.
- Cấu hình dựa trên [ví dụ chính thức SonarSource](https://github.com/SonarSource/docker-sonarqube/blob/master/example-compose-files/sq-with-postgres/docker-compose.yml).

## 6. Troubleshooting

### 6.1 Progress lines `[n/7]` — dùng để định vị lỗi

`setup.ps1` in mốc `[n/7]` trước mỗi giai đoạn; giai đoạn DB còn có dòng con `[migrationIndex/6]`. Màu: header `[n/7]` = cyan, dòng con `- ...` = xám nhạt, hoàn tất mỗi bước = xanh lá, prompt/warning = vàng.

**Dòng progress cuối cùng trên màn hình = bước đang chạy khi lỗi xảy ra.**

| Progress line | Giai đoạn | Lỗi thường gặp → Cách xử lý |
| --- | --- | --- |
| `[1/7]` Checking prerequisites | .NET SDK 10, đọc `.env` | Chưa cài .NET SDK 10 → cài đúng major 10. `.env` đã tồn tại → prompt `[O]verwrite / [K]eep / [A]bort` (Enter = Keep; Overwrite backup ra `.env.bak` rồi sinh lại từ `.env.example`). `-NonInteractive` bỏ qua prompt. |
| `[2/7]` Resolving credentials | Sinh/dùng lại password, service key, admin/owner/operator password | `Existing database volumes found` → volume cũ cần lại password gốc trong `.env` (setup không tự xóa data); hoặc chạy `-RecreateDb` nếu chấp nhận mất data dev. `Existing service keys differ` → user-secrets 3 service lệch nhau, sửa tay. |
| `[3/7]` Validating configuration | Check key ≥32 ký tự, policy password, 6 port | `Invalid port` → biến port không phải số 1–65535. Password admin/owner/operator không đạt 8–15 ký tự/đủ loại ký tự → sửa trong `.env`. |
| `[4/7]` Initializing databases | Compose config → (drop volume nếu `-RecreateDb`) → `up --wait` 6 DB → probe auth → migration | Treo lâu ở `Starting database containers` → Docker Desktop chưa chạy / port `5441–5446` bị chiếm (`docker compose -f compose.schema-integration.yml ps` + `logs <tên-db>`). `authentication failed` → password trong `.env` khác password đã init volume (fix bằng `-RecreateDb` hoặc khôi phục password cũ). Lỗi SQL khi init → `docker logs <tên-db-container>`, dòng log chỉ đúng file `.sql` bị lỗi. Dòng con `[migrationIndex/6]` cho biết DB service nào (user→iot) đang fail. |
| `[5/7]` Configuring user-secrets | Ghi/đồng bộ connection string, URL, admin/owner/operator credential vào user-secrets theo `.env`; xóa khóa optional (JWT PEM, SMTP) không còn trong `.env` | `Cannot configure ... user-secrets` → thư mục UserSecrets bị khóa/đầy; chạy lại bằng `-SkipUserSecrets` rồi dùng runner. |
| `[6/7]` Preparing frontend environment | Copy `FE/.env`, MapTiler key, AI endpoints; khởi động SonarQube; nếu `-WithAiCamera`: kiểm tra model/network, dò image + container AI | `Configure MapTiler key directly in FE/.env` → key chứa ký tự đặc biệt, sửa tay trong `FE/.env`. `SonarQube startup failed` → volume Sonar cũ lệch `SONAR_DB_PASSWORD`, khôi phục password gốc vào `.env`. `AI model assets are missing` → khôi phục file model đã tracked. `Docker network smartpark-schema_default not found` → chạy setup không `-SkipDatabase` trước. |
| `[7/7]` Restoring dependencies | `dotnet restore` | Restore fail → kiểm tra mạng/proxy NuGet; hoặc bỏ qua với `-SkipRestore`. |

### 6.2 Lỗi đã biết — Triệu chứng → Nguyên nhân → Cách xử lý

**[4/7] — `ERROR: relation "users" already exists` (hoặc bảng base khác) ở dòng con `[migrationIndex/6]`**

- **Nguyên nhân:** docker init đã chạy đủ script SQL trên volume mới, nhưng runner áp lại cùng các file base.
- **Cách xử lý:** đã fix trong `apply-workflow-migrations.ps1` — probe sentinel trước khi áp: schema hiện tại → skip + verify, DB trống → apply, schema cũ → báo chạy `-RecreateDb`. Nếu vẫn gặp, kiểm tra volume đang dùng đúng chưa và xem log container DB.

**[5/7] — `password authentication failed for user "smartpark_user"` (bug 28P01) khi chạy BE trực tiếp từ Visual Studio/`dotnet run`**

- **Triệu chứng:** chạy qua runner `run-schema-service.ps1` không bị, nhưng VS/`dotnet run` báo 28P01.
- **Nguyên nhân:** user-secrets lưu connection string chứa password cũ, lệch với password volume PostgreSQL đã init; `DbConnectionStringBuilder` không tokenize được giá trị legacy nên `[2/7]` không đọc lại được password, và `[5/7]` cũ chỉ ghi key thiếu nên không bao giờ sửa giá trị lệch.
- **Cách xử lý:** đã fix — `[5/7]` ghi đè mọi giá trị user-secrets lệch theo `.env` mỗi lần chạy (và xóa khóa optional không còn trong `.env`), `[2/7]` parse password bằng regex fallback khi tokenizer fail, các conflict `... differs from .env` ở `[3/7]` bị bỏ. Chạy lại `.\setup.ps1` để đồng bộ.

**[6/7] (ai-rest/ai-live) — `Docker network smartpark-schema_default not found`**

- **Nguyên nhân:** network này chỉ tồn tại sau khi schema DBs được dựng.
- **Cách xử lý:** chạy setup **không** `-SkipDatabase` trước, rồi chạy lại với `-WithAiCamera`.

**[6/7] (ai-rest/ai-live) — build lần đầu chậm (~5–10 phút)**

- **Nguyên nhân:** PyTorch CPU wheels + PaddleOCR warm-up.
- **Cách xử lý:** bình thường; các lần sau dùng cache và setup bỏ qua build nếu image/container đã có.

**[6/7] (ai-rest/ai-live) — cảnh báo container dùng image cũ**

- **Nguyên nhân:** image `smartpark-ai:local` đã được build lại nhưng container còn trỏ image ID cũ.
- **Cách xử lý:** setup không tự rebuild mà recreate bằng `--force-recreate --no-build`. Chỉ dùng `.\setup.ps1 -WithAiCamera -RebuildAi` khi image hiện tại hỏng/thiếu thư viện.

**[6/7] (ai-rest/ai-live) — container báo unhealthy**

- **Nguyên nhân:** container/image lỗi hoặc thiếu package.
- **Cách xử lý:** xem log `docker compose -p smartpark-ai --env-file .env -f compose.ai.yml logs --tail 200`, rồi chỉ rebuild có xác nhận bằng `-RebuildAi` nếu image là nguyên nhân. Khi image có nhưng chưa có container: chọn `S` dùng image sẵn có, `R`/`C` rebuild có cache/sạch, `K` bỏ AI, `A` dừng setup.

**Ghi chú (ai-rest/ai-live):** kết nối DB trong container dùng biến môi trường rời (`IOT_DATABASE_HOST=iot-db`, port `5432`), không dùng DSN URL vì password có thể chứa ký tự `@`.

**Volume cũ (schema cũ hơn baseline hiện tại):** chạy `.\setup.ps1 -RecreateDb` để build lại 6 DB theo schema canonical; runner tự phân biệt DB trống / schema hiện tại / schema cũ và chỉ áp script khi cần. Chi tiết ở [LOCAL-SETUP.md](LOCAL-SETUP.md).

**Frontend (Docker) — `[vite] (client) Pre-transform error: Failed to resolve import "<package>" from "src/..."`**

- **Triệu chứng:** Container `smartpark-app-frontend-1` báo lỗi `Internal server error: Failed to resolve import "..."` hoặc `Pre-transform error: Failed to resolve import ... Does the file exist?` (ví dụ `motion/react`, `animejs`).
- **Nguyên nhân:** Mã nguồn vừa thêm dependency mới vào `FE/package.json`, nhưng Docker Compose đang mount named volume `fe-node-modules` vào `/app/node_modules`. Docker giữ nguyên cache volume cũ từ các lần chạy trước chứ không tự động đồng bộ package mới.
- **Cách xử lý:** Chọn một trong hai cách:
  - **Cách 1 (Nhanh nhất — không cần restart):** Chạy `npm install` trực tiếp vào container đang chạy:
    ```powershell
    docker exec -it smartpark-app-frontend-1 npm install
    ```
  - **Cách 2 (Làm mới volume sạch):** Dừng frontend, xóa volume cache cũ và build/chạy lại:
    ```powershell
    docker compose -f compose.app.yml stop frontend
    docker volume rm smartpark-app_fe-node-modules
    .\scripts\run-app-service.ps1 -Service Frontend
    ```
  *(Nếu chạy frontend trên host bằng `npm run dev`, chỉ cần chạy `cd FE; npm install`)*

> Khi gặp lỗi mới: **note lại dòng `[n/7]` (hoặc `[migrationIndex/6]`) + thông báo lỗi** vào mục này để dev sau tra cứu nhanh.

## 7. Advanced Options

### 7.1 Flags của `setup.ps1`

| Flag | Ý nghĩa |
| --- | --- |
| `-SkipDatabase` | Bỏ qua bước `[4/7]`: không init DB, không migrate. Vẫn dựng credential. |
| `-SkipRestore` | Bỏ qua bước `[7/7]`: không `dotnet restore`. |
| `-SkipUserSecrets` | Bỏ qua bước `[5/7]`: giữ nguyên user-secrets cũ. |
| `-RecreateDb` | **Phá hủy:** xóa schema volume rồi init lại 6 DB (mất dữ liệu dev). Chỉ dùng khi schema layout thay đổi. |
| `-CredentialMode Team -TeamEnvPath <file>` | Dùng credential từ file team thay vì sinh local. Xem [mục 5.2](#52-team-credentials). |
| `-SkipSonarQube` | Không khởi động SonarQube (mặc định chạy cùng setup). |
| `-NonInteractive` | Bỏ qua prompt `.env` overwrite; tự động Keep nếu `.env` đã tồn tại. |
| `-WithAiCamera` | Kiểm tra model/network và dựng 2 container AI (`ai-rest` :5001, `ai-live` :5002). Chỉ build khi image chưa có hoặc khi có `-RebuildAi`. Yêu cầu schema DBs đang chạy. |
| `-RebuildAi` | Đi cùng `-WithAiCamera`: buộc build lại image AI có cache rồi start; không dùng một mình. |
| `-WithSonarQube` | **Deprecated:** SonarQube đã chạy mặc định; flag vẫn được nhận để lệnh cũ không lỗi nhưng không còn tác dụng. |

> **CẢNH BÁO — trước khi chạy `-RecreateDb`:** flag này xóa schema volume và làm mất toàn bộ dữ liệu dev trong 6 DB. Chỉ chạy khi chấp nhận mất dữ liệu hoặc khi schema layout đã đổi và bắt buộc init lại.

### 7.2 Credentials, user-secrets và DB volume

- **Local reuse:** setup dùng lại credential đã có trong `.env`/user-secrets; chỉ sinh khi thiếu. Các API dùng cùng service key trên máy này.
- **`Team/local conflict`:** setup dừng nếu credential Team khác cấu hình local đã có; không tự ghi đè để tránh phá môi trường đang chạy.
- **`[5/7]` ghi đè user-secrets:** mỗi lần chạy setup, user-secrets được đồng bộ theo `.env` — giá trị lệch bị ghi đè, khóa optional (JWT PEM, SMTP) không còn trong `.env` bị xóa. Muốn giữ user-secrets cũ thì dùng `-SkipUserSecrets` + runner, **không** chạy trực tiếp từ Visual Studio.
- **Password volume DB:** đổi password trong `.env` **không** đổi password đã init trong PostgreSQL volume. Nếu volume cũ có password khác, phải khôi phục password gốc trong `.env`; chỉ `-RecreateDb` mới tạo lại DB với password mới (kèm mất dữ liệu).
- **Tài khoản seed:** admin/owner/operator được UserService seed khi service khởi động lần đầu; đổi password trong `.env` không đổi password đã seed trong DB. Driver demo `driver@gmail.com / Password@123` được DataSeeder tạo trong code.

### 7.3 Ports

| Thành phần | Port | Ghi chú |
| --- | --- | --- |
| User/Facility/Operation/Payment/Notification API | 5035 / 5045 / 5055 / 5065 / 5068 | Docker app stack bind 127.0.0.1 |
| User/Facility/Operation DB | 5441 / 5442 / 5443 | Bind loopback (127.0.0.1) |
| Payment/Notification/IoT DB | `5444` / `5445` / `5446` | Bind loopback (`127.0.0.1`) |
| `ai-rest` / `ai-live` | `5001` / `5002` | Chỉ dựng bằng `.\setup.ps1 -WithAiCamera` |
| Frontend (Vite) | `5173` | Host hoặc Docker |
| SonarQube UI | `9000` | Mặc định của setup |

DB đều bind loopback. Giao tiếp API xuyên máy cần URL host truy cập được, listener/firewall phù hợp và cùng service key; setup không tự mở mạng. Cấu hình URL qua `SMARTPARK_SERVICE_USER_URL` / `SMARTPARK_SERVICE_PARKING_URL` / `SMARTPARK_SERVICE_RESERVATION_URL` / `SMARTPARK_SERVICE_PAYMENT_URL` / `SMARTPARK_SERVICE_NOTIFICATION_URL`.

### 7.4 DB volume và migration

- Stack DB: 6 service `user-db` / `facility-db` / `operations-db` / `payment-db` / `notification-db` / `iot-db`; DB vật lý `smartpark_user` / `smartpark_facility` / `smartpark_operations` / `smartpark_payment` / `smartpark_notification` / `smartpark_iot`.
- Container name cố định cho DB chính: `facility-db-1`, `operations-db-1` (dùng trong script/DB tool).
- Runner migration probe trạng thái: DB trống → áp canonical; schema hiện tại → skip + verify; schema cũ → báo chạy `-RecreateDb`.
- Chuyển từ script setup cũ: xem [UPDATE_SCRIPT_GUIDE.md](UPDATE_SCRIPT_GUIDE.md).

### 7.5 Cập nhật `.env` — chạy lại script gì

Đổi giá trị trong `.env` không cần chạy full setup; chạy đúng đích theo bảng:

| Đổi giá trị | Chạy lại |
| --- | --- |
| Giá trị container dùng (`SMARTPARK_SERVICE_KEY`, password admin/owner/operator) | `.\scripts\run-app-service.ps1 -Service All -NoBuild` — recreate container với env mới, không cần build image |
| Giá trị runner host dùng theo phạm vi service | Restart `.\scripts\run-schema-service.ps1 -Service X` (private JWT settings chỉ tới UserService) |
| Signing key / kid / issuer / audience / JWKS path | User-secrets: `./setup.ps1 -SkipDatabase -SkipRestore`, rồi restart UserService; container: `./scripts/run-app-service.ps1 -Service User -NoBuild`. Đổi trust settings thì recreate consumer liên quan. Giữ key qua restart thông thường; rotation có giới hạn ở LOCAL-SETUP §5.5. |
| Parking-history service JWT key paths | `.\setup.ps1 -SkipDatabase -SkipRestore`, restart User and Operation host processes; Docker: `.\scripts\run-app-service.ps1 -Service User -NoBuild` and `.\scripts\run-app-service.ps1 -Service Operation -NoBuild`. No database recreation. |
| Chạy Visual Studio/`dotnet run` (user-secrets) | `.\setup.ps1 -SkipDatabase -SkipRestore` — bước `[5/7]` ghi đè user-secrets lệch |
| `SMARTPARK_PAYOS_*` (PaymentService) | `.\scripts\run-app-service.ps1 -Service Payment
.\scripts\run-app-service.ps1 -Service Notification -NoBuild` (container) hoặc rerun `.\setup.ps1 -SkipDatabase -SkipRestore` (user-secrets). Rỗng = sandbox emulation. |
| Port DB `SMARTPARK_DB_*_PORT` | `.\setup.ps1 -SkipRestore` rồi restart runner |
| MapTiler / AI key cho FE | Sửa trực tiếp `FE/.env` + restart Vite — setup không ghi đè file đã có giá trị |
| `VITE_*` của FE container / port trong compose | Sửa `compose.app.yml` rồi chạy lại runner |

> **Ngoại lệ — password gắn với DB volume:** đổi `SMARTPARK_DEV_PASSWORD` (hoặc password tài khoản seed) khi volume đã init không áp dụng vào PostgreSQL — phải khôi phục giá trị gốc, `-RecreateDb` (mất dữ liệu), hoặc đổi trong DB. Container sẽ unhealthy; setup báo `authentication failed`.

Luôn start container qua `run-app-service.ps1` (hoặc `.cmd`) — nút Start trong Docker Desktop / `docker start` chạy lại image và env cũ, không build/recreate. Khi pull code mới, xem thêm [mục 8](#8-pull-branch-mới--cập-nhật-image-service-và-schema-db).

### 7.6 Thêm key mới vào `.env.example` và `.env`

Thêm key vào `.env.example` chưa đủ — phải wire theo consumer và tự thêm giá trị vào `.env` local (setup không copy key lạ vào `.env` đã tồn tại):

- BE container → thêm `environment:` trong `compose.app.yml` dạng `NewKey: ${NEW_KEY:?...}`.
- BE host runner → key đặt tên `Section__Key` qua loader theo phạm vi service; private JWT settings chỉ tới UserService. Tên `SMARTPARK_*` cần thêm dòng mapping trong `run-schema-service.ps1`.
- VS/user-secrets → thêm vào `$desired` bước `[5/7]` của `setup.ps1` (optional key: thêm cả `$removable`).
- Sinh/validate tự động → bổ sung bước `[2/7]`/`[3/7]`.
- FE host → `FE/.env.example` (+ bước `[6/7]` nếu muốn auto-fill); FE container → `environment:` của service `frontend`.

Checklist đầy đủ và lệnh kiểm chứng: [SmartParking_Env_Config_SKILL_v1.0.md](docs/07-skills/SmartParking_Env_Config_SKILL_v1.0.md).

### 7.7 Tài liệu liên quan

- [LOCAL-SETUP.md](LOCAL-SETUP.md) — setup local, Docker app stack, volume, AI camera và credential chi tiết.
- [UPDATE_SCRIPT_GUIDE.md](UPDATE_SCRIPT_GUIDE.md) — cấu trúc `setup.ps1`, runner app và cách sửa script.
- [schema-integration.md](docs/02-architecture/database/schema-integration.md) — cấu trúc DB, seed demo và naming.
- [workflow-upgrades-2026-10-08.md](docs/02-architecture/database/schema-integration.md) — lịch sử workflow migration.
- [scripts/database/seeds/README.md](scripts/database/seeds/README.md) — phân biệt seed demo với seed canonical.
- [SmartParking_Env_Config_SKILL_v1.0.md](docs/07-skills/SmartParking_Env_Config_SKILL_v1.0.md) — quy tắc cập nhật `.env` và thêm key mới theo consumer.

## 8. Pull branch mới — cập nhật image service và schema DB

Nếu setup báo Facility thiếu `structure_maintenance_windows`, sao lưu `smartpark_facility` rồi chạy lệnh dưới đây từ thư mục repo. Lệnh bổ sung riêng schema SPARK-238 vào volume Facility hiện có. Sau đó chạy lại setup.

```powershell
.\scripts\apply-workflow-migrations.ps1 -Service Parking -SchemaRoot . -UpgradeFacilityMaintenance
.\setup.ps1
```

`git pull` **không** tự cập nhật Docker: container vẫn chạy image build từ code cũ, và PostgreSQL volume vẫn giữ schema cũ. Bỏ qua mục này bạn sẽ test nhầm bản cũ. Triệu chứng điển hình:

- route mới trả `404` (middleware ghi `Request reached the end of the middleware pipeline without being handled`);
- service log báo `Npgsql.PostgresException ... 42P01: relation "..." does not exist` hoặc `42703: column "..." does not exist`;
- UI thiếu màn hình/panel mới dù file đã có trong `FE/src`;
- Postman fail hàng loạt `404`/`405`/`500`/`503` dù code trong repo đúng.

### 8.1 Sau khi pull, chạy đúng những gì

| Branch mới thay đổi | Việc phải làm | Lệnh |
| --- | --- | --- |
| Code service BE (`.cs`, `Program.cs`, `docker/Dockerfile.backend`, `compose.app.yml`) | Build lại image + recreate container | `.\scripts\run-app-service.ps1 -Service All` (một service thì `-Service Parking` / `-Service User` / `-Service Operation` / `-Service Payment`) |
| Schema SQL: `scripts/database/microservices/*.sql` | Clean DB được tạo từ base file; DB đã khởi tạo không bị chạy lại base. Runner chỉ có phần User media upgrade đã giới hạn; các thay đổi schema khác cần migration được review riêng | `.\setup.ps1 -SkipRestore` (kiểm tra cả 6 DB) hoặc `.\scripts\apply-workflow-migrations.ps1 -Service Parking -SchemaRoot .` (verify một DB) |
| FE source (`FE/src/**`) | Không cần làm gì — container chạy Vite dev + HMR và bind mount trực tiếp `FE/` | Hard reload trang (`Ctrl+Shift+R`) |
| FE dependency (`FE/package.json`, `FE/package-lock.json`) | Cài lại package trong container (volume `fe-node-modules` giữ cache cũ) | `docker exec -it smartpark-app-frontend-1 npm install` — chi tiết ở [mục 6.2](#62-lỗi-đã-biết--triệu-chứng--nguyên-nhân--cách-xử-lý) |
| `.env` / `.env.example` | Xem [mục 7.5](#75-cập-nhật-env--chạy-lại-script-gì) và [mục 7.6](#76-thêm-key-mới-vào-envexample-và-env) | — |

Thứ tự khuyến nghị khi không chắc branch đổi gì:

```powershell
git pull
.\setup.ps1 -SkipRestore                    # kiểm tra schema volume hiện có + đồng bộ user-secrets (không xóa dữ liệu)
.\scripts\run-app-service.ps1 -Service All  # build lại image từ code vừa pull rồi recreate container
```

Lưu ý:

- Migration cần 6 container DB đang chạy — kiểm tra bằng `docker compose --project-name smartpark-schema --env-file .env -f compose.schema-integration.yml ps`.
- `apply-workflow-migrations.ps1` kiểm tra sentinel và áp các script canonical tương ứng trên **cả** DB trống và DB đã ở schema hiện tại, nên chạy lại là idempotent.
- DB ở **schema legacy** (có bảng cũ nhưng thiếu sentinel) thì runner **dừng** và yêu cầu `-RecreateDb` — xem cảnh báo ở [mục 8.5](#85-không-được-làm-gì-khi-chưa-chấp-nhận-mất-dữ-liệu).
- `.\setup.ps1` hỏi `[O]verwrite / [K]eep / [A]bort` khi `.env` đã tồn tại (**Enter = Keep** — không mất credential local).

### 8.2 Những cách chạy **không** cập nhật image (nguồn của "vẫn là bản cũ")

| Cách chạy | Vì sao vẫn là code cũ |
| --- | --- |
| Nút **Start** trong Docker Desktop | Chạy lại container/image sẵn có; không build, không recreate |
| `docker start <container>` | Như trên |
| `.\scripts\run-app-service.ps1 -Service X -NoBuild` | Cố ý bỏ build — chỉ dùng khi image đã được build từ đúng commit |
| `docker compose ... up -d` (thiếu `--build`) | Compose dùng lại image `smartpark/*:local` đang có |

`run-app-service.ps1` mặc định chạy `docker compose up -d --build`, nên **luôn start container qua script này** sau khi pull.

### 8.3 Kiểm tra image/container có đúng bản vừa pull không

```powershell
git log -1 --format='%h %cI %s'                        # commit đang làm việc
docker image inspect "smartpark/parking-service:local" --format "{{.Created}}"
docker ps --format "table {{.Names}}\t{{.Image}}\t{{.CreatedAt}}"
```

Container có `CreatedAt` **cũ hơn** image `Created` ⇒ container vẫn là bản cũ; chạy lại `.\scripts\run-app-service.ps1 -Service <service>` để recreate. Đổi `parking-service` thành `user-service` / `reservation-service` / `payment-service` / `frontend` khi kiểm tra service khác.

Cách nhanh để biết container có route mới chưa (không cần token — `404` = route thiếu, `401` = route tồn tại):

```powershell
$code = curl.exe -s -o NUL -w "%{http_code}" http://localhost:5045/api/parking-lots/00000000-0000-0000-0000-000000000000/maintenance-windows
Write-Host "GET /maintenance-windows -> $code"
```

### 8.4 Kiểm tra DB đã có bảng mới chưa

```powershell
docker compose --env-file .env -f compose.schema-integration.yml exec -T facility-db psql -U smartpark_facility -d smartpark_facility -At -c "SELECT to_regclass('structure_maintenance_windows') IS NOT NULL;"
docker compose --env-file .env -f compose.schema-integration.yml exec -T operations-db psql -U smartpark_operations -d smartpark_operations -At -c "SELECT to_regclass('structure_release_receipts') IS NOT NULL;"
```

`t` = bảng đã có; `f` = thiếu ⇒ chạy lại bước migration ở [mục 8.1](#81-sau-khi-pull-chạy-đúng-những-gì). Thay container/DB theo service khi cần.

### 8.5 Không được làm gì khi chưa chấp nhận mất dữ liệu

Các lệnh sau **xóa toàn bộ dữ liệu dev** trong 6 DB; chỉ dùng khi thật sự cần (ví dụ schema legacy) và đã backup:

- `.\setup.ps1 -RecreateDb`
- `docker compose ... down -v`
- `docker volume prune` / `docker volume rm smartpark-schema_*`

`.\scripts\stop-app-service.ps1 -Service All` chỉ dừng container và **giữ nguyên volume**.

### 8.6 Nhiều checkout song song trên cùng một máy

- `compose.app.yml` dùng project cố định `smartpark-app` và container name cố định (`smartpark-app-parking-service-1`, `smartpark-app-frontend-1`, …). Chạy app stack ở checkout thứ hai sẽ **recreate container của checkout thứ nhất**. Kiểm tra container đang phục vụ checkout nào:
  ```powershell
  docker inspect smartpark-app-frontend-1 --format "{{json .Mounts}}"
  ```
- `scripts/run-app-service.ps1` và `compose.schema-integration.yml` luôn dùng **container name cố định** cho DB (`facility-db-1`, `operations-db-1`, …). Nếu branch đổi schema nhiều và cần test song song với lane khác, giữ nguyên container/port và tạo **database khác tên** trong cùng container (migration script luôn trỏ vào tên DB canonical nên phải nạp thủ công):
  ```powershell
  docker exec facility-db-1 psql -w -U smartpark_facility -d smartpark_facility -c "CREATE DATABASE smartpark_facility_<task>"
  docker cp scripts/database/microservices/02-facility-service-db.sql facility-db-1:/tmp/01.sql
  docker exec facility-db-1 psql -w -U smartpark_facility -d smartpark_facility_<task> -v ON_ERROR_STOP=1 -f /tmp/01.sql
  ```
  Sau đó trỏ API/runner sang DB đó qua `ConnectionStrings__Parking` (port giữ nguyên, xem [mục 7.3](#73-ports)); xóa an toàn khi xong bằng `DROP DATABASE IF EXISTS smartpark_facility_<task>`. **Không** xóa/recreate container `facility-db-1` — lane khác đang dùng chung.

### 8.7 Tài liệu triển khai liên quan

Own-profile schema, shared RabbitMQ, configuration and safe database recreation: [SPARK-248 deployment guide](docs/04-testing/reports/SPARK-248/follow-up.md).
# Cloudinary media configuration (SPARK-373)

Optional backend settings are `SMARTPARK_CLOUDINARY_CLOUD_NAME`, `SMARTPARK_CLOUDINARY_API_KEY`, and `SMARTPARK_CLOUDINARY_API_SECRET`; add them privately to an existing ignored `.env`. Setup never generates them. `SMARTPARK_USER_MEDIA_ENABLED=false` keeps User media disabled by default. Credentials reach four .NET backends and both Python processes, never the frontend. See the [consumer map and safe rotation/removal procedure](docs/07-skills/SmartParking_Env_Config_SKILL_v1.0.md#cloudinary-development-media-settings-spark-373).

For direct .NET launches, rerun `./setup.ps1 -SkipDatabase -SkipRestore`, then restart affected processes. For containers use the normal recreation procedure; credential changes require no database reset. [Automatic deletion is deferred](docs/05-project-management/decision-log/2026-11-06-user-media-cleanup-deferral.md); timestamps and expired-read checks are in the foundation scope.
