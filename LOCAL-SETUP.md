# Chạy SmartParking local trên Windows

Tài liệu onboarding chi tiết cho môi trường local. Happy path nằm ở [TL;DR](#tldr-happy-path) và các mục 1–4; phần nâng cao (volume, migration, AI camera, Team credential) ở mục 5–7. Không sửa `setup.ps1`/script khi chỉ muốn chạy local.

## TL;DR happy path

```powershell
# Mở terminal tại root checkout vừa clone
git branch --show-current          # nhánh làm việc mặc định: develop
.\setup.ps1                        # dựng DB + credential + SonarQube + restore
# Cấu hình RSA/JWT ổn định theo mục 5.5 trước khi chạy shared JWT
.\scripts\run-app-service.ps1 -Service All   # chạy app stack, gồm Assistant nếu đã bật
# Mở http://localhost:5173
```

## 1. Prerequisites

Chatbot API demo độc lập: xem [hướng dẫn chạy và phạm vi dữ liệu mẫu](docs/03-design/ai/archive/design-history.md#legacy-guide--chatbot-scaffold--demo-api--hướng-dẫn-chạy-và-phạm-vi). Chạy opt-in bằng tham số lệnh, không thuộc `setup.ps1`/Compose; chưa kết nối tài khoản, DB hay dịch vụ AI.

Checklist trước khi setup:

- [ ] **Windows PowerShell 5.1+**, **.NET SDK 10** (`dotnet --version` trả major 10).
- [ ] **Docker Desktop đang chạy**, Docker Compose hỗ trợ `up --wait` (v2.17+).
- [ ] **Node.js + npm** nếu chạy frontend trực tiếp trên host. Docker app stack dùng Node 22 trong image, không cần cài Node trên host.
- [ ] **Git** và đúng branch: `git branch --show-current` (mặc định `develop`).
- [ ] **Port rảnh:** API `5035/5045/5055/5065/5068`, FE `5173`, SonarQube `9000`, DB `5441–5446`, AI (tùy chọn) `5001/5002`.

`setup.ps1` được lưu trong Git và **không chứa mật khẩu cố định**. Dùng trực tiếp `.\setup.ps1` ở repo root.

### Thuật ngữ nhanh

| Thuật ngữ | Nghĩa ngắn gọn |
| --- | --- |
| **Schema volume** | Named volume Docker giữ dữ liệu PostgreSQL. Xóa volume = mất dữ liệu dev. |
| **Runner** | `scripts/run-schema-service.ps1` chạy một API với biến môi trường nạp từ `.env`. |
| **user-secrets** | Kho secret .NET cho Visual Studio/`dotnet run`; setup đồng bộ từ `.env` ở `[5/7]`. |
| **Canonical script** | Chỉ các file SQL trong `scripts/database/microservices`; Compose không mount hoặc chạy thư mục overlay. |
| **Sentinel** | Bảng/cột đánh dấu schema đã đúng để runner biết có cần áp migration hay không. |
| **Block-list** | Danh sách script legacy bị runner chặn, không được áp lại. |

## 2. First-time Setup

```powershell
.\setup.ps1
```

`setup.ps1` làm các việc sau:

1. Tạo `.env` từ `.env.example`; **giữ nguyên** giá trị đã cấu hình, chỉ sinh phần còn thiếu (password PostgreSQL, service key, password Admin/owner/operator).
2. Dựng **6 PostgreSQL DB** theo `compose.schema-integration.yml` (`user`, `facility`, `operations`, `payment`, `notification`, `iot`).
3. Probe authentication từng DB và áp workflow migration đúng trạng thái schema.
4. Đồng bộ user-secrets cho User/Facility/Operation/Payment theo `.env` ở `[5/7]`.
5. Dựng SonarQube (mặc định) và restore solution ở `[7/7]`.
6. Setup mặc định để các API và frontend khởi động riêng theo [mục 3](#3-run-application). Assistant local mặc định đã bật; đặt cờ `false` rõ ràng nếu không chạy chatbot trong Docker của nhóm.

### AI Chatbot bằng Docker

Hướng dẫn QA hiện hành: [setup máy mới/add-on, dữ liệu và test theo role](docs/04-testing/assistant-handoff-testing.md). Máy local chưa có bộ signing/TLS/keyring có thể chạy:

```powershell
if (!(Test-Path .env)) { Copy-Item .env.example .env }
./scripts/setup-assistant-docker.ps1 -Initialize
```

Initializer tạo JWT/PFX/TLS riêng dưới `.cache/assistant-docker` và giữ cấu hình knowledge hiện có. Docker local/QA có sẵn cặp 0.4.1 trong repo. Bật Guest release và chat đăng nhập theo hướng dẫn bên dưới sau khi kiểm cặp đã duyệt. Máy đã có User signing key trong root `.env` nhưng chưa có Assistant/User TLS dùng `./scripts/setup-assistant-docker.ps1 -Initialize -UseExistingSigningKey` để giữ private key, xuất đúng public key và tạo PFX/keyring/TLS riêng. Nếu key chỉ ở user-secrets, chuyển đúng key sang file private và cấu hình root `.env` trước. Với máy đã có bộ Assistant/TLS, giữ bộ hiện có; runner tự thêm các biến Assistant còn thiếu sau preflight, không ghi đè cấu hình cũ.


### Existing MVP environment after SPARK-272 integration

Keep the seeded databases and existing credentials. Do not repeat setup/database initialization, seed, migration or reset for this integration. The environment owner must add the following values manually to the actual `.env`; the integration does not edit it:

```dotenv
# Existing optional development bootstrap; blank preserves the old pending account.
DevelopmentOperator__Email=
# Development service-to-service HTTP only; Assistant reads still require HTTPS.
SMARTPARK_RESERVATION_FACILITY_ALLOW_HTTP=true
SMARTPARK_OPERATION_DOCKER_TLS_CERTIFICATE_PATH=<approved-existing-PFX-path>
SMARTPARK_OPERATION_DOCKER_TLS_CERTIFICATE_PASSWORD=<matching-existing-password>
SMARTPARK_ASSISTANT_DOCKER_OPERATIONS_CA_PATH=<matching-public-CA-path>
Assistant__Reads__Operations__Origin=https://operation-service:8443
Assistant__Reads__Search__Origin=https://operation-service:8443
```

Use the already verified Operations PFX/password/CA, and retain User TLS, User JWT signing/public trust, Operations signing/public-key mounts and restricted broker identities. Choose approved certificate paths that survive container recreation; no old container or cache wrapper is consulted by the standard runner. Assistant receives only the public CA. An explicitly blank `DevelopmentOperator__Email` skips optional development bootstrap only; it does not activate, modify or reassign the old Operator. Use the existing MVP fixture accounts. Omit the key to retain the original bootstrap default. Setup user-secrets and the host runner honor the same precedence.

After separate runtime approval and manual configuration, run `powershell.exe -NoProfile -File scripts/check-assistant-setup.ps1 -EnvPath .env`, then `powershell.exe -NoProfile -File scripts/run-app-service.ps1 -Service All -NoLogWindow`. Keep the default build behavior so the Assistant image is built from the integrated source; restarting an existing image or using `-NoBuild` does not verify the new source. Record source revision/worktree manifest, resulting image ID and deployed container image ID for acceptance. These commands have NOT been executed against the real environment in the `96db96aa` integration step.

The SPARK-272/SPARK-244 realtime implementation and normal configuration are reused. Do not add polling or hide warning banners. Owner capacity remains a Facility/FE contract verification item. PostgreSQL pricing, public API, authenticated widget and realtime need fresh runtime acceptance after approval; previous live evidence belongs to the earlier source revision.

#### Discovery and reservation

Discovery and reservation run with the normal application services. Configure the existing Operations signing key, its matching Facility/Payment public key, User JWT/JWKS trust and the three restricted reservation broker identities. Bind the durable audit queues before starting the services. The Development Compose network uses the explicit local HTTP transport settings. Use HTTPS outside Development.

Run `.\setup.ps1` to prepare the normal database and broker project. Configure broker permissions and durable bindings. For an authorized MVP seed, follow the seed guide to bootstrap the Admin, verify policy history, build the seed dependencies and disconnect other database clients. Use PowerShell 7.6 for `pwsh -NoProfile -File .\scripts\seed-mvp-data.ps1 -Preview` and then `pwsh -NoProfile -File .\scripts\seed-mvp-data.ps1`. Start the application with `.\scripts\run-app-service.ps1 -Service All`.

**Smoke test cách ly cho tester.** Mở Docker Desktop ở chế độ Linux containers và chạy từ thư mục gốc bằng Windows PowerShell 5.1+ hoặc PowerShell 7+:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/test-assistant.ps1 -Suite Docker
```

Bộ test tự tạo PostgreSQL, JWT và tài liệu FAQ mẫu. Tester có thể chạy trước khi chuẩn bị `.env`, tài khoản UserService và provider key. Test build image `smartpark/assistant:local`, kiểm Settings, quyền Admin/Driver, FAQ và lịch sử qua lần chạy lại setup, rồi dọn container và volume test.

**Chạy chatbot cùng stack của nhóm.** Chuẩn bị cấu hình bên dưới để test bằng tài khoản UserService và dữ liệu của môi trường QA.

Trên máy mới, sao chép `.env.example` thành `.env`. Docker tự tạo bảng Assistant trong `smartpark_iot` cùng các bảng IoT khi khởi tạo volume mới. Chuẩn bị các đầu vào local sau để setup và runner `All` chạy container Assistant.

| Cấu hình | Giá trị dùng ở máy dev |
| --- | --- |
| `SMARTPARK_ASSISTANT_DOCKER_ENABLED` | Mặc định `true` để setup và `-Service All` chạy Assistant sau khi chuẩn bị JWT/TLS/keyring. Đặt `false` rõ ràng để không chạy Assistant. |
| `SMARTPARK_JWT_PRIVATE_KEY_PEM_BASE64` | Cấu hình khóa RSA riêng của UserService theo mục 5.5. Giữ khóa đang dùng nếu môi trường đã có. |
| `Assistant__Jwt__PublicKeyFile`, `Assistant__Jwt__Issuer`, `Assistant__Jwt__Audience` | Public PEM tương ứng và issuer/audience đang dùng của UserService. Docker mặc định dùng `SmartParking.UserService` và `SmartParking`. |
| `Assistant__Management__KeyDirectory` | Thư mục keyring ghi được và giữ lâu dài. Với DB Assistant đã cấu hình, giữ đúng keyring và certificate của DB đó. |
| `Assistant__Management__KeyEncryptionCertificatePath`, `Assistant__Management__KeyEncryptionCertificatePassword` | File PFX bảo vệ keyring, có private key và mật khẩu tương ứng. Dùng PFX riêng cho môi trường dev. |
| `Assistant__Guest__KnowledgeDirectory` | Docker mặc định dùng cặp 0.4.1 dưới `docs/03-design/ai/smartparkdocker/knowledge/0.4.1/`. Đặt đường dẫn nếu cần dùng một bộ đã duyệt khác. [Cách lưu và xuất bản knowledge](docs/03-design/ai/chatbot-design.md#knowledge-and-faq) |
| `Assistant__Guest__ReleaseEnabled`, `Assistant__Chat__ReleaseEnabled` | Mặc định `true` cho Guest và chat có xác thực. Admin vẫn quản lý công tắc chung và từng cấu hình API. |
| `Assistant__Reads__User__Enabled`, `Assistant__Reads__Operations__Enabled`, `Assistant__Reads__Search__Enabled` | Mặc định `true`. User origin mặc định `https://user-service:8443`. Operations/Search origins để trống; read đang bật cần HTTPS origin được chủ môi trường cấp và Assistant tin cậy. Freshness tìm bãi mặc định 60 giây, clock skew 5 giây. |

Ở Docker mode, `SMARTPARK_ASSISTANT_URL` và `ConnectionStrings__IoT` không bắt buộc: setup tự tạo connection string IoT từ `SMARTPARK_DEV_PASSWORD` và dùng cổng `SMARTPARK_ASSISTANT_DOCKER_PORT`. Hai khóa này chỉ cần khi chạy Assistant bằng host runner. UserService vẫn cần một nguồn private JWT hợp lệ (`SMARTPARK_JWT_PRIVATE_KEY_PEM_BASE64` hoặc `SMARTPARK_JWT_PRIVATE_KEY_FILE`) và Assistant cần public key tương ứng. Provider key không nằm trong `.env`. Sau khi container chạy, Admin nhập key tại **AI Chatbot** trên thanh điều hướng Admin.

**Các bước cho máy mới:** chạy từ root repo. Không chép template đè lên `.env` đã có.

```powershell
./setup.ps1
./setup.ps1 -AssistantCheck
./scripts/run-app-service.ps1 -Service All
```

Setup local tự thêm các biến Assistant còn thiếu từ `.env.example`, mặc định `Assistant__Faq__Pipeline=llm`, và gọi initializer khi máy chưa có bộ bảo vệ. Initializer chuẩn bị JWT/TLS/keyring local và giữ các lựa chọn `false`/`legacy` đã khai báo; không tự bật lại một cấu hình bị tắt chủ động. Nếu máy đã chạy UserService, giữ nguyên khóa đang dùng: đọc nhánh **máy đã chạy hệ thống** trong hướng dẫn tester, hoặc dùng `-Initialize -UseExistingSigningKey` với nguồn khóa hiện có đã xác minh. Không tạo khóa thay thế để vượt lỗi mismatch. Checker chỉ đọc; `UNVERIFIED` không có nghĩa runtime đã sẵn sàng. Có thể dùng `./scripts/setup-assistant-docker.ps1 -ValidateOnly` để kiểm tra đầu vào Docker trước khi chạy.

Setup hoàn tất index lịch sử cho DB Assistant còn nguyên trạng: revision 0, đang tắt, chưa có chat, credential, receipt, diagnostic hoặc tool run. Sau đó chạy lại setup không thay dữ liệu/settings. DB đã dùng nhưng thiếu migration history phải backup và áp dụng file `scripts/database/migrations/20261201_iot_assistant_history.sql` theo kế hoạch được duyệt; không reset volume. Kiểm inventory bằng `./scripts/apply-workflow-migrations.ps1 -Service Iot -SchemaRoot . -PlanAssistant`. Giữ certificate/keyring gốc và chỉ đặt `SMARTPARK_ASSISTANT_DOCKER_USE_EXISTING_KEYRING=true` sau khi xác minh khớp DB. Không khôi phục unique index một-chat cũ bằng cách xóa chat.

Ví dụ nâng cấp local **sau khi đã duyệt SQL**, dùng đúng container mặc định bên dưới. Nếu tên project/container khác thì xác minh lại target trước; không chạy ví dụ trên DB khác. Giữ backup chỉ trong `.cache`, không đưa vào Git.

```powershell
$null = New-Item -ItemType Directory -Path .cache -Force
$dumpName = 'iot-before-assistant-history-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.dump'
docker exec smartpark-schema-iot-db-1 pg_dump -U smartpark_iot -d smartpark_iot -Fc -f "/tmp/$dumpName"
if ($LASTEXITCODE -ne 0) { throw 'Backup failed; stop here.' }
docker cp "smartpark-schema-iot-db-1:/tmp/$dumpName" ".cache/$dumpName"
if ($LASTEXITCODE -ne 0) { throw 'Backup copy failed; stop here.' }
docker stop smartpark-app-assistant-1
if ($LASTEXITCODE -ne 0) { throw 'Could not stop Assistant; review before continuing.' }
Get-Content -Raw -Encoding UTF8 scripts/database/migrations/20261201_iot_assistant_history.sql |
    docker exec -i smartpark-schema-iot-db-1 psql -X -U smartpark_iot -d smartpark_iot -v ON_ERROR_STOP=1
if ($LASTEXITCODE -ne 0) { throw 'Migration failed; review transaction state before restarting Assistant.' }
./scripts/run-app-service.ps1 -Service Assistant -NoBuild
```

**Sau setup:** Admin vào **AI Chatbot**, thêm cấu hình provider/model/API key, **Test connection → Enable** cấu hình và bật **System chatbot** khi đã sẵn sàng. Các bước Admin này vẫn cần làm; cờ env mặc định bật không tự xác nhận API key, không tự bật lại setting đã tắt và không bỏ qua quyền Admin. Không đặt key thật vào `.env.example`, lệnh shell hoặc report.

**Operations HTTPS trong app stack chính:** `scripts/run-app-service.ps1` giữ HTTP `8080` và chọn `compose.operation-tls.yml` để mở thêm HTTPS nội bộ `8443` khi đã cấu hình PFX Operations. Không publish thêm port ra host. Chủ môi trường điền ba khóa dưới đây bằng bộ certificate đã duyệt; runner/setup không tạo hay thay credential:

```dotenv
SMARTPARK_OPERATION_DOCKER_TLS_CERTIFICATE_PATH=<existing-operations-server.pfx>
SMARTPARK_OPERATION_DOCKER_TLS_CERTIFICATE_PASSWORD=<existing-pfx-password>
SMARTPARK_ASSISTANT_DOCKER_OPERATIONS_CA_PATH=<matching-public-ca.crt>
Assistant__Reads__Search__Origin=https://operation-service:8443
Assistant__Reads__Operations__Origin=https://operation-service:8443
```

Helper kiểm private key, mật khẩu, thời hạn, SAN `operation-service`, server-auth EKU và chain tới CA đã cấu hình. Assistant chỉ mount public CA qua `compose.assistant-operations-trust.yml`; giữ nguyên User CA và keyring riêng, không nhận server PFX/password của Operations. Địa chỉ HTTPS bên ngoài vẫn dùng được với trust store hệ thống hoặc public CA được cấu hình, không bắt buộc local PFX. Template không tự điền origin. Khi read local đang bật mà thiếu material hợp lệ, checker/setup báo lỗi; tắt read không phải nghiệm thu demo. Sau khi owner duyệt cấu hình/môi trường, dùng `./setup.ps1 -AssistantCheck`, runner Operation rồi Assistant để kiểm kết nối thật. Không khôi phục Discovery subsystem, pricing bindings, service key hoặc bỏ TLS validation.

FAQ/history chỉ cần các đầu vào Assistant. Để tìm bãi, xe và lịch đặt hoạt động đầy đủ, User/Operations/Facility/Payment cùng TLS, service trust và discovery phải chạy theo cấu hình stack tương ứng. Xem phần Discovery ở trên; bật read flag không thay thế các phụ thuộc này. Host runner cần override các read origin thành HTTPS listener thật trên máy host, không dùng tên DNS Docker. Sau đổi `.env`, recreate container bằng runner; khởi động lại Vite nếu đổi `FE/.env`. Setup giữ URL Assistant không rỗng trong `FE/.env` và báo nếu khác cổng Docker — kiểm tra URL đó thay vì tự ghi đè.

Nếu chưa có bộ khóa dev, có thể tạo bằng PowerShell 7 trong **một thư mục mới ngoài repo**. Cặp JWT này dành riêng cho UserService local. PFX dùng một khóa RSA khác. Nạp PEM riêng vào cấu hình UserService theo mục 5.5.

```powershell
$devKeys = Join-Path $env:LOCALAPPDATA ('SmartPark-Assistant-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $devKeys | Out-Null
New-Item -ItemType Directory -Path (Join-Path $devKeys 'keyring') | Out-Null
$jwt = [Security.Cryptography.RSA]::Create(2048)
$protection = [Security.Cryptography.RSA]::Create(2048)
$cert = $null
try {
    [IO.File]::WriteAllText((Join-Path $devKeys 'user-private.pem'), $jwt.ExportPkcs8PrivateKeyPem())
    [IO.File]::WriteAllText((Join-Path $devKeys 'user-public.pem'), $jwt.ExportSubjectPublicKeyInfoPem())
    $password = (Get-Credential -UserName 'assistant-keyring' -Message 'Choose a password for the local PFX').GetNetworkCredential().Password
    $request = [Security.Cryptography.X509Certificates.CertificateRequest]::new('CN=SmartPark Assistant local',
        $protection, [Security.Cryptography.HashAlgorithmName]::SHA256, [Security.Cryptography.RSASignaturePadding]::Pkcs1)
    $now = [DateTimeOffset]::UtcNow
    $cert = $request.CreateSelfSigned($now.AddMinutes(-5), $now.AddYears(1))
    [IO.File]::WriteAllBytes((Join-Path $devKeys 'assistant.pfx'),
        $cert.Export([Security.Cryptography.X509Certificates.X509ContentType]::Pfx, $password))
} finally {
    if ($cert) { $cert.Dispose() }
    $jwt.Dispose()
    $protection.Dispose()
    Remove-Variable password -ErrorAction SilentlyContinue
}
Write-Host "Local setup files: $devKeys"
```

Chọn thư mục con `keyring` cho `Assistant__Management__KeyDirectory`. Với bộ knowledge riêng, dùng thư mục chuyên biệt cho Markdown và manifest. Giữ khóa ký JWT, `.env` và các file cá nhân ngoài hai thư mục được mount cho Assistant.

```powershell
# Kiểm tra cấu hình trước khi dựng stack
.\setup.ps1 -AssistantCheck

# Máy mới, sau khi đã điền cấu hình và mở Docker Desktop
.\setup.ps1 -SkipSonarQube
.\scripts\run-app-service.ps1 -Service All

# Máy đã chạy stack DB, chỉ bổ sung hoặc cập nhật Assistant
.\scripts\run-app-service.ps1 -Service Assistant
```

Assistant nằm trong project Docker `smartpark-app`, cổng mặc định `http://localhost:5076`. Runner nối frontend Docker với cổng của Assistant đang healthy và giữ nguyên URL host đã cấu hình trong `FE/.env`. `-Service Assistant` cũng cập nhật frontend Docker nếu frontend đang chạy. Dùng `-NoBuild` khi các image đã có và chỉ đổi cấu hình. `-WithAssistant` vẫn dùng được để chạy setup một lần. Nếu container Assistant đời cũ còn chạy trong project `smartpark-assistant`, dừng container cũ trước khi chuyển và giữ nguyên volume, PFX và keyring.

Đường dẫn public PEM, PFX, keyring và knowledge có thể ghi tương đối so với thư mục chứa file `.env` khi dùng Docker. Mỗi thành viên giữ file cấu hình và vật liệu khóa của mình ngoài Git.

`/health/live` kiểm container sống. Từ thanh điều hướng Admin, mở **AI Chatbot** để nhập provider key, chọn model, bật cấu hình và provider, rồi bật chatbot. Để kiểm FAQ, dùng `/api/assistant/status` và xác nhận `data.guestFaq=true`. Xem log local bằng `docker logs smartpark-app-assistant-1`.

Để kiểm tìm bãi và tra lịch với API thật, bật từng cờ `Assistant__Reads__*__Enabled` sau khi nhận HTTPS origin mà container truy cập và tin cậy được. Dùng [hướng dẫn QA owner reads](docs/04-testing/assistant-handoff-testing.md#6-test-tích-hợp-owner-sau-khi-môi-trường-sẵn-sàng) để cấu hình và đối chiếu dữ liệu test.

**Đọc xe UserService qua HTTPS trong Docker.** Chuẩn bị PFX TLS có private key, còn hạn và SAN `user-service`, cùng CA công khai đã ký chứng chỉ đó. Dùng chứng chỉ TLS riêng với khóa ký JWT và PFX bảo vệ keyring. Điền các giá trị local trong root `.env`.

| Biến | Giá trị |
| --- | --- |
| `SMARTPARK_USER_DOCKER_TLS_ENABLED` | `true` |
| `SMARTPARK_USER_DOCKER_TLS_CERTIFICATE_PATH` | Đường dẫn PFX TLS tương đối theo root `.env` hoặc tuyệt đối |
| `SMARTPARK_USER_DOCKER_TLS_CERTIFICATE_PASSWORD` | Mật khẩu PFX local |
| `SMARTPARK_ASSISTANT_DOCKER_USER_CA_PATH` | Đường dẫn CA public dạng PEM `.crt` |
| `Assistant__Reads__User__Enabled` | `true` |
| `Assistant__Reads__User__Origin` | `https://user-service:8443` |

Chạy lần lượt hai runner sau. User mở HTTPS cổng 8443 trong Docker network. Assistant cài CA vào trust store của container mỗi lần khởi động và preflight kiểm tra PFX có SAN `user-service`; nếu thiếu SAN, setup dừng trước khi dựng container. Cổng HTTP của frontend và User trên host tiếp tục phục vụ luồng đăng nhập hiện có.

```powershell
.\scripts\run-app-service.ps1 -Service User -NoBuild -NoLogWindow
.\scripts\run-app-service.ps1 -Service Assistant -NoBuild -NoLogWindow
```

`User`/`All` chọn `compose.user-tls.yml` khi TLS được bật. Setup Assistant chọn `compose.assistant-trust.yml` khi có CA public. Khi gia hạn, dùng đường dẫn chứng chỉ mới rồi chạy lại hai runner để Compose cập nhật mount. Nghiệm thu bằng Driver thật hỏi `Xe của tôi`, đối chiếu với My Vehicles. Danh sách rỗng cần hiện rõ rỗng; lỗi TLS hoặc owner cần hiện lỗi nguồn.

Với volume IoT có sẵn mà phần chatbot còn trống, runner Assistant bổ sung các bảng trong một transaction. Với DB đã chạy S05, sao lưu, dừng Assistant cũ và áp migration mới theo [hướng dẫn hội thoại](docs/03-design/ai/archive/design-history.md#legacy-guide--conversation-and-recovery--approval-and-scope) trước khi dựng bản mới. Setup kiểm tra schema đã nâng cấp. Nếu DB đã có credential hoặc lịch sử, kiểm tra keyring và PFX là bộ gốc rồi đặt `SMARTPARK_ASSISTANT_DOCKER_USE_EXISTING_KEYRING=true` để dùng tiếp. Keyring DPAPI từ host Windows cần quy trình chuyển đổi riêng trước khi dùng Linux container. Khi sao lưu, giữ DB, keyring và PFX cùng nhau. Xem [ma trận nghiệm thu](docs/04-testing/assistant-handoff-testing.md).

### Cảnh báo ghi đè và mất dữ liệu

Nếu `.env` đã tồn tại, setup hỏi `[O]verwrite / [K]eep / [A]bort` (**Enter = Keep**). Với `-WithAssistant`, setup giữ file đã qua preflight và bỏ câu hỏi ghi đè.

> **CẢNH BÁO — ghi đè cấu hình:** chọn `O` sẽ backup `.env` hiện tại ra `.env.bak` rồi sinh lại `.env` từ `.env.example`. Password/key đang dùng có thể bị thay; chỉ chọn `O` khi chấp nhận cấu hình lại. `-NonInteractive` tự động Keep.

> **CẢNH BÁO — ghi đè user-secrets:** `[5/7]` ghi đè giá trị user-secrets lệch theo `.env` và xóa khóa optional (JWT PEM, SMTP) không còn trong `.env` mỗi lần chạy setup. Muốn giữ user-secrets cũ: dùng `-SkipUserSecrets` + runner, **không** chạy trực tiếp từ Visual Studio.

> **CẢNH BÁO — mất dữ liệu:** **không chạy `-RecreateDb` ở lần setup đầu.** Flag này xóa schema volume và init lại 6 DB, làm mất dữ liệu dev. Chi tiết ở mục 7.3.

Cấu hình `.cache/qa-local.json` cũ **được giữ nguyên**, nhưng runner hiện tại đọc `.env`. Không commit `.env`, user-secrets hoặc thư mục workflow keys.

### Chỉ cấu hình backend, chưa dựng database

```powershell
.\setup.ps1 -SkipDatabase
# Khi đã restore package trước đó, có thể bỏ qua restore:
.\setup.ps1 -SkipDatabase -SkipRestore
```

`-SkipDatabase` không tạo hay cập nhật schema. Chạy lại setup bình thường trước khi chạy API nếu database chưa sẵn sàng.

### Tài khoản được seed

- Admin: xem `SMARTPARK_ADMIN_PASSWORD` trong `.env`; email mặc định `admin@smartpark.local`.
- Owner/operator: UserService seed thêm `owner@smartpark.local` và `operator@smartpark.local` khi service khởi động; password từ `.env` (`SMARTPARK_OWNER_PASSWORD`, `SMARTPARK_OPERATOR_PASSWORD`).
- UserService **chỉ tạo lần đầu** và không thay mật khẩu tài khoản đã có.
- Driver demo: `driver@gmail.com / Password@123` do `DataSeeder` tạo trong code. Sau khi UserService đã chạy, chạy `.\scripts\seed-demo-site.ps1` để thêm vehicle demo `51A-123.45` vào Driver Account; script không cần media storage và có thể chạy lại an toàn.

## 3. Run Application

Chọn **một** trong hai cách; không chạy đồng thời vì cùng dùng port `5035/5045/5055/5065/5068`.

### 3.1 Docker app stack (BE + FE)

Yêu cầu `setup.ps1` đã chạy xong (6 DB healthy và network `smartpark-schema_default` tồn tại). Không cần cài .NET/Node trên host sau lần build đầu.

```powershell
.\scripts\run-app-service.ps1 -Service User
.\scripts\run-app-service.ps1 -Service Facility
.\scripts\run-app-service.ps1 -Service Operation
.\scripts\run-app-service.ps1 -Service Payment
.\scripts\run-app-service.ps1 -Service Assistant
.\scripts\run-app-service.ps1 -Service Frontend
.\scripts\run-app-service.ps1 -Service All        # cả app stack, gồm Assistant khi đã bật
.\scripts\run-app-service.ps1 -Service Notification
```

| Container | Host URL | Ghi chú |
| --- | --- | --- |
| `smartpark-app-user-service-1` | http://localhost:5035 | `/health`; seed admin/owner/operator khi start |
| `smartpark-app-facility-service-1` | http://localhost:5045 | `/health`; dùng `facility-db` |
| `smartpark-app-operation-service-1` | http://localhost:5055 | `/health`; dùng `operations-db` |
| `smartpark-app-payment-service-1` | http://localhost:5065 | `/health`; dùng `payment-db`; PayOS rỗng = sandbox emulation |
| `smartpark-app-notification-service-1` | http://localhost:5068 | `/health`; dùng `notification-db` |
| `smartpark-app-frontend-1` | http://localhost:5173 | Vite dev + HMR, bind mount `FE/` |

> **Lưu ý chuyển tiếp v1.1 / Fix2FA:** Mã nguồn trên branch `Fix2FA` đã dùng `FacilityService` tại `src/Services/FacilityService/` (dùng `facility-db` trên port 5442) theo SRS v1.1 (quyết định V11-09). `OperationService` tại `src/Services/OperationService/` dùng `operations-db` trên port 5443 và triển khai luồng Parking Operations. Các port và contract API vẫn giữ nguyên tính tương thích.

- Mỗi lệnh build image nếu cần, chạy đúng một service và mở một cửa sổ CMD theo dõi log.
- `-NoBuild` chạy nhanh khi image đã có; `-NoLogWindow` cho CI/automation.
- Double-click được: `scripts\run-*.cmd` hoặc `scripts\run-all-apps.cmd`.
- Dừng stack (giữ volume): `.\scripts\stop-app-service.ps1 -Service All`.
- Log một service: `docker compose --project-name smartpark-app --env-file .env -f compose.app.yml logs --tail 200 <service>`.

Compose file là compose.app.yml; image backend dùng docker/Dockerfile.backend với build arg SERVICE (UserService/FacilityService/OperationService/PaymentService/NotificationAuditService).

Reservation service JWT dùng PEM inline khi không cấu hình file key. Nếu điền `SMARTPARK_OPERATION_FACILITY_PRIVATE_KEY_PATH` hoặc `SMARTPARK_FACILITY_OPERATION_PUBLIC_KEY_PATH`, `scripts/run-app-service.ps1` kiểm tra đó là file tồn tại và tự thêm `compose.reservation-private-key.yml` / `compose.reservation-public-key.yml`. Đường dẫn tương đối được tính từ root repo. Chạy Compose trực tiếp với file key phải thêm override tương ứng bằng `-f`; base Compose không mount key khi đường dẫn trống. Chỉ Operations nhận private key; Facility và Payment nhận public key. Sau thay đổi, chạy lại runner cho service liên quan để recreate container, không cần đổi dữ liệu DB.

> **CẢNH BÁO:** không đặt `VITE_MAPTILER_API_KEY` rỗng trong Compose — biến rỗng sẽ ghi đè key trong `FE/.env` đang bind mount. Nếu port `5035/5045/5055/5065/5068` đang bị runner host chiếm, dừng runner host trước khi chạy container.

### 3.2 Runner trên host (Visual Studio / `dotnet run`)

Mở bốn terminal PowerShell riêng tại repo:

```powershell
.\scripts\run-schema-service.ps1 -Service User
```

```powershell
.\scripts\run-schema-service.ps1 -Service Facility
```

```powershell
.\scripts\run-schema-service.ps1 -Service Operation
```

```powershell
.\scripts\run-schema-service.ps1 -Service Payment
```

Runner dùng `.env` cho connection string, shared service key, Admin/owner/operator và tùy chọn SMTP/JWT/workflow keys. Khi chạy trực tiếp bằng Visual Studio, user-secrets đã được `[5/7]` đồng bộ theo `.env`; nếu tự sửa secrets sau đó, chạy lại `.\setup.ps1` (hoặc dùng runner) để đồng bộ lại. DB port đổi bằng `SMARTPARK_DB_*_PORT` trong `.env`; các API giữ port `5035/5045/5055/5065/5068`.

| Service | HTTP API | PostgreSQL host port | Database |
| --- | --- | --- | --- |
| User | http://localhost:5035 | 5441 | smartpark_user |
| Facility | http://localhost:5045 | 5442 | smartpark_facility |
| Operation | http://localhost:5055 | 5443 | smartpark_operations |
| Payment | http://localhost:5065 | 5444 | smartpark_payment |
| Notification | http://localhost:5068 | 5445 | smartpark_notification |
| IoT | — | 5446 | smartpark_iot |

`FacilityService` là tên mới của `ParkingService`. Runner vẫn nhận `-Service Parking` để tương thích lệnh cũ. Giữ nguyên các khóa `ConnectionStrings:Parking`, `Services:Parking`, biến `SMARTPARK_*PARKING*` và UserSecretsId cũ. Database theo baseline develop là `smartpark_facility` / `smartpark_operations`; API routes và port không đổi.

### 3.3 Frontend trên host

```powershell
cd FE
npm install
npm run dev
```

Vite chạy mặc định tại http://localhost:5173. Setup sao chép `FE/.env.example` sang `FE/.env` nếu chưa có và **giữ nguyên file đã cấu hình**. Điền MapTiler key của bạn nếu giao diện cần bản đồ (xem mục 5.2).

### Local captcha configuration

For Docker local testing, `SMARTPARK_TURNSTILE_ENABLED` in the root `.env` configures both UserService verification and the frontend widget. After changing it, apply both containers:

```powershell
.\scripts\run-app-service.ps1 -Service User -NoBuild -NoLogWindow
.\scripts\run-app-service.ps1 -Service Frontend -NoBuild -NoLogWindow
```

Reload the browser afterward. For a frontend running directly on the host, align `VITE_TURNSTILE_ENABLED` in `FE/.env` with UserService and restart Vite. The widget is enabled by default; disabling its display does not bypass backend verification or validate account credentials.

## 4. Verify Setup

Checklist sau khi setup và chạy app:

- [ ] **6 DB container chạy:**

  ```powershell
  docker compose --env-file .env -f compose.schema-integration.yml ps
  ```

- [ ] **4 API health 200** (khi runner/container đã chạy):

  ```powershell
  Invoke-WebRequest http://localhost:5035/health -UseBasicParsing
  Invoke-WebRequest http://localhost:5045/health -UseBasicParsing
  Invoke-WebRequest http://localhost:5055/health -UseBasicParsing
  Invoke-WebRequest http://localhost:5065/health -UseBasicParsing
  Invoke-WebRequest http://localhost:5068/health -UseBasicParsing
  ```

- [ ] **FE mở được** tại http://localhost:5173.
- [ ] **Đăng nhập được admin/owner/operator** (password trong `.env`) và driver demo `driver@gmail.com / Password@123`.
- [ ] **Seed demo site** sau khi UserService đã khởi động lần đầu:

  ```powershell
  .\scripts\seed-demo-site.ps1
  ```

  Script tạo tenant `DEMO-OWNER`, site `DEMO-HQ`, 1 floor, 1 zone, 8 slot (6 `CAR` + 2 `MOTORCYCLE`), operator grant và capacity pools. Chạy lại an toàn (idempotent). Nếu báo thiếu owner/operator, chạy `.\scripts\run-schema-service.ps1 -Service User` một lần rồi seed lại. Script không in password.
- **Pass demo:** chạy `.\scripts\seed-demo-pass-offers.ps1` sau khi đã seed site. Script chỉ ghi gói MONTHLY cùng giá CAR `500.000 VND` và MOTORCYCLE `300.000 VND` vào OperationsDb/PaymentDb; không mở gói YEARLY.
- [ ] **SonarQube** mở được tại http://localhost:9000 (xem [mục 5.3](#53-sonarqube)).

## 5. Optional Features

### 5.1 AI camera

`.\setup.ps1 -WithAiCamera` kiểm tra 7 model file trong `src/Services/IoTService/python-ai/models` và network `smartpark-schema_default`, rồi dựng 2 container từ `compose.ai.yml` (project `smartpark-ai`): `ai-rest` tại http://localhost:5001, `ai-live` tại http://localhost:5002. **Không thêm flag thì không build/chạy gì thuộc AI.** Flag chỉ hợp lệ khi chạy full setup (cần schema DBs đang chạy, không dùng chung `-SkipDatabase`) và cần `SMARTPARK_DEV_PASSWORD` trong `.env`.

Setup chỉ build khi cần:

| Trạng thái | Hành vi |
| --- | --- |
| Image `smartpark-ai:local` chưa có | Build + `up -d --wait` (lần đầu ~5–10 phút do PyTorch CPU wheels + PaddleOCR warm-up, tốn RAM) |
| Image có, chưa có container | In playbook A–E, probe thư viện một lần, hỏi `[S] Start / [R] Rebuild / [C] Clean rebuild / [K] Skip AI / [A] Abort`; `-NonInteractive` mặc định Start |
| Image + container đã có | Bỏ qua build, `up -d --wait --no-build` |
| Container dùng image ID cũ | Cảnh báo, recreate bằng `--force-recreate --no-build`, không tự build |
| Container unhealthy | Không tự rebuild, in `logs --tail 200` và hướng dẫn |

`-RebuildAi` chỉ dùng cùng `-WithAiCamera` để buộc build lại có cache. "Skip" chỉ bỏ build; setup vẫn gọi `up --no-build` để đảm bảo container chạy (chọn `K` mới bỏ toàn bộ AI). Nếu probe thư viện fail, setup cảnh báo và không tự rebuild; chọn `R`/`C` hoặc chạy lại với `-RebuildAi` sau khi xác nhận. Thiếu model file thì setup dừng trước khi build/chạy AI và liệt kê file thiếu; thiếu network `smartpark-schema_default` thì chạy setup không `-SkipDatabase` trước.

Kiểm tra nhanh:

```powershell
docker image inspect smartpark-ai:local --format '{{.Id}}|{{.Created}}|{{.Size}}'
docker compose -p smartpark-ai --env-file .env -f compose.ai.yml ps --all
docker compose -p smartpark-ai --env-file .env -f compose.ai.yml logs --tail 200
docker run --rm --entrypoint python smartpark-ai:local -c "import cv2,numpy,scipy,torch,paddleocr,ultralytics,psycopg,flask; print('AI_IMAGE_OK')"
```

### 5.2 Frontend `.env`, email OTP và MapTiler

- Setup sao chép `FE/.env.example` sang `FE/.env` nếu chưa có; giá trị đã cấu hình được giữ nguyên, chỉ điền khi trống.
- Điền `VITE_MAPTILER_API_KEY` trong root `.env` hoặc file Team, hoặc trực tiếp trong `FE/.env`.
- Bật OTP email: điền `SMARTPARK_SMTP_HOST`, `SMARTPARK_SMTP_PORT`, `SMARTPARK_SMTP_USERNAME`, `SMARTPARK_SMTP_PASSWORD`, `SMARTPARK_SMTP_FROM` vào root `.env`, rồi khởi động lại UserService. Runner host và container app stack (`compose.app.yml`) đều chuyển các giá trị này sang cấu hình `Otp:Smtp`; với container, chạy lại `run-app-service.ps1 -Service User -NoBuild` để nạp env mới.
- JWT dùng chung giữa các service cần RSA signing key ổn định. Cấu hình và giới hạn Development ở [mục 5.5](#55-jwt-ổn-định-và-jwks-spark-327).
- Không tự điền credential SMTP hoặc MapTiler của người khác.

### 5.3 SonarQube

SonarQube được dựng tự động cùng setup; bỏ qua bằng `-SkipSonarQube`. `-SkipDatabase` chỉ dựng credential, không khởi động container. UI mặc định http://localhost:9000 — lần đầu đăng nhập `admin/admin` và đổi password trên UI. `SONAR_DB_PASSWORD` được sinh khi thiếu và giữ nguyên giá trị đã cấu hình. Compose riêng `compose.sonar.yml` giữ dữ liệu trong named volumes; setup không tự tiếp quản container Sonar cũ.

### 5.4 Credential Team và URL xuyên máy

Xem [QUICK_START.md](QUICK_START.md) để dùng `-CredentialMode Team -TeamEnvPath <file>`, `-SkipUserSecrets`, URL service xuyên máy (`SMARTPARK_SERVICE_*_URL`) và MapTiler. Xem [UPDATE_SCRIPT_GUIDE.md](UPDATE_SCRIPT_GUIDE.md) để backup script local trước khi chuyển sang setup tracked. Setup **không thay password Admin đã có trong DB**.

### 5.5 JWT ổn định và JWKS (SPARK-327)

UserService là nơi duy nhất giữ RSA private key và phát access JWT **RS256, 900 giây**. Các service khác chỉ nhận issuer, audience và địa chỉ JWKS chứa public key. Reservation first slice bổ sung JWT/JWKS middleware riêng trong Operations; xem mục 5.6 để bật HTTP JWKS cho local. Không suy ra Facility/Payment đã có middleware tương đương chỉ từ cấu hình trust. Build/runtime của reservation slice vẫn cần kiểm chứng theo checklist bên dưới.

Thêm thủ công các khóa sau vào `.env` đã có, hoặc điền placeholder sau khi setup tạo `.env` mới:

```dotenv
SMARTPARK_JWT_ISSUER=SmartParking.UserService
SMARTPARK_JWT_AUDIENCE=SmartParking
SMARTPARK_JWT_KEY_ID=smartpark-local-01
SMARTPARK_JWT_PRIVATE_KEY_PEM_BASE64=replace-with-base64-rsa-private-key
SMARTPARK_JWT_JWKS_PATH=/.well-known/jwks.json
```

`replace-with-*` không phải private key. Setup không sinh RSA key, không tự merge key template mới vào `.env` hiện có và không thay signing key khi chọn Keep. Enter và `-NonInteractive` giữ `.env`; Overwrite vẫn backup thành `.env.bak` rồi tạo lại từ template, nên cần tự khôi phục signing key mong muốn trước khi chạy UserService. Bảo vệ cả `.env.bak` như secret. Không cần recreate database cho thay đổi JWT.

**Tạo key local bằng OpenSSL đi kèm Git for Windows, từ PowerShell 5.1+:** ví dụ sau tạo RSA 3072 bit (tối thiểu được chấp nhận là 2048), ghi PEM và Base64 vào thư mục cá nhân ngoài checkout, không in private key ra console. Không chạy lại để thay key đang dùng.

Cần cài Git for Windows tại `C:\Program Files\Git`; nếu cài ở nơi khác, sửa `$openssl` cho đúng đường dẫn. Dán và chạy toàn bộ block bên dưới cùng lúc. Script gọi executable trực tiếp nên không cần `openssl` trong PATH, dừng khi lỗi và mở file Base64 bằng Notepad khi thành công.

```powershell
& {
    $ErrorActionPreference = 'Stop'
    $openssl = 'C:\Program Files\Git\mingw64\bin\openssl.exe'
    $keyDir = Join-Path $env:LOCALAPPDATA 'SmartPark\keys'
    $pemFile = Join-Path $keyDir 'userservice-rs256.pem'
    $base64File = Join-Path $keyDir 'userservice-rs256.base64.txt'

    if ((Test-Path $pemFile) -or (Test-Path $base64File)) {
        throw 'Key files already exist. Check them before generating another key.'
    }

    New-Item -ItemType Directory -Force -Path $keyDir | Out-Null

    & $openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:3072 -out $pemFile
    if ($LASTEXITCODE -ne 0) { throw 'Key generation failed.' }

    [IO.File]::WriteAllText(
        $base64File,
        [Convert]::ToBase64String([IO.File]::ReadAllBytes($pemFile)),
        [Text.UTF8Encoding]::new($false)
    )

    notepad $base64File
}
```

Mở file `.base64.txt` bằng editor cá nhân và **tự dán** nguyên dòng vào `SMARTPARK_JWT_PRIVATE_KEY_PEM_BASE64` trong ignored `.env`. Đây là Base64 của **toàn bộ nội dung PEM**, không phải DER và **không phải mã hóa bảo mật**. Giữ quyền đọc file cho tài khoản cần sử dụng; không gửi file, key, `.env`, user-secrets hoặc ảnh màn hình chứa key lên Git/chat/log. Không thêm key vào `FE/.env`, build arguments hoặc cấu hình consumer.

**Tương thích và lỗi cấu hình:** `SMARTPARK_JWT_PRIVATE_KEY_PEM` / `Jwt:PrivateKeyPem` cũ vẫn được hỗ trợ. Nên chuyển sang Base64 để tránh khác biệt xuống dòng giữa `.env`, PowerShell và Docker. Nếu điền cả hai, cả hai phải import được và đại diện **cùng RSA key**; giá trị khác nhau hoặc malformed khiến startup thất bại với lỗi không chứa key. Key đã cấu hình luôn được kiểm tra, không fallback sang key khác. Legacy stable PEM không có `KeyId` được gán `kid` ổn định từ public-key thumbprint.

| Trường hợp | Hành vi |
| --- | --- |
| Development standalone, không key và không `Jwt:KeyId` | Cho phép ephemeral RSA; JWT cũ mất hiệu lực sau restart, không dùng cho shared JWT. |
| Development shared, có `Jwt:KeyId` | Bắt buộc private key hợp lệ và ổn định. Missing/placeholder/malformed không được dùng ephemeral. Template mới khai báo KeyId nên cần điền key trước khi chạy. |
| Ngoài Development | Bắt buộc key hợp lệ cùng issuer/audience hợp lệ; startup fail khi thiếu hoặc sai. |

**Áp dụng cấu hình:** chạy `./setup.ps1 -SkipDatabase -SkipRestore` để bước `[5/7]` đồng bộ user-secrets qua stdin, rồi restart UserService khi chạy VS/direct `dotnet run`. Host runner `./scripts/run-schema-service.ps1 -Service User` đọc `.env` mỗi lần start. Docker: `./scripts/run-app-service.ps1 -Service User -NoBuild` recreate container với env mới; khi đổi issuer/audience/path, recreate các consumer nữa. Lần đầu sau thay đổi code phải build image bằng runner không có `-NoBuild`. Giữ nguyên key và kid qua restart thông thường. Không dùng `docker start` để nạp cấu hình mới.

Thứ tự cấu hình ASP.NET mặc định: command line > environment > Development user-secrets > `appsettings.{Environment}.json` > `appsettings.json`. Runner chủ động ánh xạ `.env` vào environment; chạy VS trong terminal sạch để tránh biến cũ ghi đè user-secrets. Loader mặc định loại private JWT variables, kể cả alias ASP.NET và giá trị kế thừa từ shell; chỉ runner UserService nhận chúng và dọn khỏi môi trường runner khi kết thúc. Bảng ánh xạ đầy đủ ở [environment skill](docs/07-skills/SmartParking_Env_Config_SKILL_v1.0.md#8-jwt-signing-and-public-trust-spark-327).

**Kiểm tra public JWKS an toàn:** sau khi chạy UserService, dùng URL UserService đã cấu hình (mặc định dưới đây). Không cần bearer token:

```powershell
$jwksResponse = Invoke-WebRequest 'http://localhost:5035/.well-known/jwks.json' -UseBasicParsing
$jwksResponse.StatusCode
$jwksResponse.Headers['Content-Type']
$jwksResponse.Headers['Cache-Control']
$jwksResponse.Content | ConvertFrom-Json | Select-Object -ExpandProperty keys
```

Kết quả chỉ có `kty`, `kid`, `use`, `alg`, `n`, `e`; không có `d`, `p`, `q`, `dp`, `dq`, `qi` hoặc cấu hình secret. Content type là `application/jwk-set+json`, cache `public, max-age=300`. `kid` phải khớp JOSE header của JWT được UserService phát; việc decode JWT chỉ để quan sát không chứng minh chữ ký hợp lệ. Contract và kiểm thử ở [JWKS API design](docs/03-design/api/userservice-jwks-api-design.md).

Consumer host nhận JWKS URI từ `SMARTPARK_SERVICE_USER_URL` + `SMARTPARK_JWT_JWKS_PATH` (mặc định `http://localhost:5035/.well-known/jwks.json`); Docker nhận `http://user-service:8080` + path. HTTP chỉ thuộc trust boundary Development local/Compose network được kiểm soát. Production phải dùng JWKS URI HTTPS đáng tin cậy hoặc transport có bảo vệ tương đương, cấu hình từ deployment; không tin URL `jku`/`x5u` do token cung cấp. Private key production cần secret store được bảo vệ, không dùng `.env` như giải pháp quản lý key production.

**Vòng đời và rotation:** implementation hiện tại chỉ publish **một key đang ký**, chưa có old/new overlap hay seamless rotation. Mỗi lần đổi key phải dùng kid mới, không tái sử dụng kid cho key khác; hiện chưa có durable key-history registry phát hiện việc tái sử dụng kid qua các lần restart. Xem đây là trách nhiệm vận hành được ghi nhận, không phải bảo đảm tự động. Rotation hoàn chỉnh ở task sau phải: publish public key mới cùng key cũ → chờ cache nhận key mới → đổi signing key/kid → giữ public key cũ ít nhất 15 phút cộng clock skew và cache/refetch margin → retire key cũ. Với cache hiện tại 5 phút và skew UserService bằng 0, tối thiểu 20 phút sau lần ký cuối bằng key cũ, tăng thêm theo cache/skew của consumer. Trước khi có overlap, thay key làm JWT cũ không còn được endpoint hiện tại xác minh; lên kế hoạch cửa sổ bảo trì/re-login, không gọi đó là seamless rotation.

JWT/JWKS không sửa technical debt đã được [ADR 2026-11-04](docs/02-architecture/architecture-decisions/authorization-freshness-and-current-access.md) chấp thuận: TOKEN có thể giữ claims/session stale đến hết thời hạn; REQUEST Account-current Saga, authorization-to-effect race và exact-session continuity là các giới hạn riêng. UserService vẫn kiểm tra session/Account/User/role hiện tại tại các điểm bảo mật hiện có; không bỏ MFA, refresh rotation hoặc revocation.

### 5.6 Reservation admission và Gate audit (SPARK-273)

**Trạng thái hiện tại (2026-11-26):** reviewed quote/admission đã được nối; chỉ gửi `quoteId`, không có `quoteVersion` hay `FacilityVersion` trên wire (`acceptedQuoteId` chỉ là tên biến Postman). `OrderId` của Operations có thể null: admission dương commits `PENDING_PAYMENT`, hold chính xác H và ý định tạo đơn bền vững; Payment tạo đơn thanh toán độc lập và là nguồn quyết định sẵn sàng checkout. Operations chỉ gắn `OrderId` khi tiêu thụ settlement thành công có thẩm quyền. Không dùng `OrderId`/`HoldExpiresAt` làm bằng chứng checkout. Coverage binding và bằng chứng thương mại được đánh giá trong admission; accepted evidence zero-deposit xác nhận `CONFIRMED` ngay, không có unpaid H; chỉ một số chức năng subscription cụ thể bị defer. HTTP `202` chỉ là đã nhận xử lý admission, không phải booking confirmed.

**Trình tự đã retirement:** B4 bỏ đường token `ADMISSION`; C bỏ workflow token `CONFIRMATION` acquire/complete/abort dành riêng cho reservation; D bỏ các worker polling authorization và unpaid hold-expiry còn lại. HTTP tra cứu metadata slot và eligibility Facility qua messaging vẫn còn. Frontend không polling định kỳ tiến trình reservation hay checkout-readiness; chỉ có SignalR, một lần đọc authoritative khi join/reconnect/phục hồi trang, và các kiểm tra trạng thái Payment QR/độc lập riêng. Xem [API design](docs/03-design/api/reservation-first-slice-api-design.md), [hướng dẫn Postman hiện tại](docs/04-testing/postman/SPARK-273-manual-test-guide.md), [deployment checklist](docs/04-testing/reports/SPARK-273-deployment-checklist.md#checkpoint-d-coordinated-cutover-and-recovery) và [Checkpoint E tester handoff](docs/04-testing/reports/SPARK-273-checkpoint-e-tester-handoff.md). Các mốc bên dưới là lịch sử, không thay thế trạng thái hiện tại này.

**Hạn mức đặt trước tùy chọn.** Với bãi tạo bằng tài khoản Owner, hãy cấu hình policy và tariff CAR rồi chọn ô CAR đủ điều kiện. Không cần seed thêm cấu hình sức chứa hoặc hạn mức để đặt ô cụ thể. Hạn mức đang hoạt động bằng 0 chặn đặt trước mới. Hạn mức dương áp dụng cho các cam kết đặt trước chồng lấn trong khoảng hiệu lực. Volume Operations đã khởi tạo cần áp dụng [các bước chuyển schema hạn mức](docs/02-architecture/database/microservices/03-parking-operations-service-db-docs.md#local-adoption-of-the-reservation-quota-schema) trước khi chạy build mới.

**Mốc lịch sử 11/11:**
 bản nháp đã có preview/review, đọc booking của Account, kiểm tra binding một lần và confirmation checkpoint. Facility producer/adapter và kiểm tra capacity/quota đã có trong bản nháp Commit 1 (chưa build/runtime verify). Producer Payment và durable commercial recovery vẫn chưa hoàn chỉnh, nên **chưa đặt chỗ thành công được**. Allowed chuyển sang `PREPARING`; không còn kết thúc cố định bằng `RESERVATION_FINALIZATION_NOT_READY`. Preview/review thiếu producer trả `503 OWNER_UNAVAILABLE`; workflow thiếu dependency giữ trạng thái chờ hoặc từ chối khi terms/deadline hết hạn. Bật RabbitMQ không tự hoàn thiện booking. Frontend chưa tích hợp; xem [API design](docs/03-design/api/reservation-first-slice-api-design.md), [producer handoff](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/6b98692b29edc421a7b282823e347fb3fa79b975/docs/05-project-management/handoffs/2026-11-09-reservation-producer-handoff.md) và [deployment checklist](docs/04-testing/reports/SPARK-273-deployment-checklist.md). Xem [hướng dẫn Postman SPARK-273](docs/04-testing/postman/SPARK-273-manual-test-guide.md) để kiểm chứng luồng reviewed reservation hiện tại.

**Confirmation checkpoint (10/11):** Dùng một `clock_timestamp()` tại checkpoint cuối sau khi giữ guard và đọc dữ liệu hiện tại; phải `< T`. Transaction có thể commit sau T, nhưng chỉ công bố confirmed sau durable commit. Không còn candidate/evidence stage, không cần `track_commit_timestamp` hoặc quyền đọc commit metadata. Compose đã bỏ setting này; agent không restart server/đổi dữ liệu. `synchronous_commit=on` vẫn áp dụng cho transaction confirmation. `CREATE IF NOT EXISTS` không nâng cấp volume cũ; nếu từng chạy schema candidate cũ, deployment owner cần kiểm kê/reconcile trước khi dùng bản mới. Xem [quyết định mới](docs/05-project-management/decision-log/2026-11-10-reservation-evaluation-checkpoint.md).

#### Chuẩn bị và điền `.env`

Thêm thủ công các key còn thiếu từ `.env.example` vào **`.env` ở root repository**. Setup không tự merge key mới vào `.env` đã tồn tại. Không đưa broker credentials vào `FE/.env`, `VITE_*`, Git hoặc log. Cấu hình đủ ba tài khoản broker trước khi khởi động ứng dụng.

Khi workflow sẵn sàng và user bắt đầu đợt kiểm chứng, thực hiện fresh build/focused tests và kiểm tra schema theo deployment checklist. Schema User/Operations phải có các bảng decision, admission, terms, confirmation checkpoint và outbox đúng phiên bản. `CREATE IF NOT EXISTS` không nâng cấp bảng cũ; thay đổi `.env` không sửa schema. Không dùng các bước dưới đây để reset/upgrade volume đang có dữ liệu. Policy defaults có seed riêng trong checklist; arrival late tolerance cần lựa chọn rõ ràng của site.

| Key | Ý nghĩa | Giá trị khi thử local |
|---|---|---|
| `SMARTPARK_RESERVATION_USER_BROKER_USER` | Username RabbitMQ cho UserService. | Username broker đã provision. |
| `SMARTPARK_RESERVATION_USER_BROKER_PASSWORD` | Password của broker account trên. | Password tương ứng. |
| `SMARTPARK_RESERVATION_OPERATION_BROKER_USER` | Username RabbitMQ cho Operations. | Username broker đã provision. |
| `SMARTPARK_RESERVATION_OPERATION_BROKER_PASSWORD` | Password của broker account trên. | Password tương ứng. |
| `SMARTPARK_RESERVATION_ALLOW_HTTP_JWKS` | Cho phép Operations tải public verification keys qua HTTP; vẫn kiểm tra chữ ký, issuer, audience và lifetime JWT. | `true` với HTTP local/protected Compose; `false` với HTTPS production. |

**Personal development cô lập:** có thể dùng lại giá trị thực của `SMARTPARK_RABBITMQ_USER` và `SMARTPARK_RABBITMQ_PASSWORD` cho các service, nếu account đó có quyền trên vhost/queues tương ứng. Đây là tài khoản RabbitMQ, không phải tài khoản Driver. Các biến chỉ chọn credentials để kết nối, **không tạo broker user**; setup không tự provision các service account này.

Ví dụ cho reservation trên máy cá nhân; thay toàn bộ placeholder trước khi chạy. Nếu key đã tồn tại, sửa dòng đó, không thêm dòng trùng:

```dotenv
SMARTPARK_RESERVATION_USER_BROKER_USER=<existing-broker-username>
SMARTPARK_RESERVATION_USER_BROKER_PASSWORD=<existing-broker-password>
SMARTPARK_RESERVATION_OPERATION_BROKER_USER=<existing-broker-username>
SMARTPARK_RESERVATION_OPERATION_BROKER_PASSWORD=<existing-broker-password>
SMARTPARK_RESERVATION_FACILITY_BROKER_USER=<existing-facility-broker-username>
SMARTPARK_RESERVATION_FACILITY_BROKER_PASSWORD=<existing-facility-broker-password>
SMARTPARK_RESERVATION_ALLOW_HTTP_JWKS=true
```

Điền **giá trị thực**, không viết `${SMARTPARK_RABBITMQ_PASSWORD}` hay tham chiếu biến khác: `scripts/load-env.ps1` không expand chúng. Broker host/port/vhost vẫn dùng cấu hình `SMARTPARK_RABBITMQ_*` hiện có. JWKS local mặc định là `http://localhost:5035/.well-known/jwks.json` trên host và `http://user-service:8080/.well-known/jwks.json` trong Compose; chỉ UserService giữ signing private key như mục 5.5.


#### Topology và Gate audit

Kiểm tra topology trước khi chạy các service:

| Destination | Vai trò |
|---|---|
| `user-account-access-v1` | Operations gửi yêu cầu; UserService nhận. |
| `operations-account-access-results-v1` | UserService gửi kết quả; Operations nhận. |
| `smartpark.operations.gate-audit.v1` | Durable fanout exchange cho Gate audit. |
| `smartpark.notification-audit.operations-gate.v1` | Durable queue do audit owner provision và bind vào exchange trên. |

MassTransit khai báo receive endpoints khi service kết nối với đủ quyền; shared/deployed topology và ACLs phải được owner kiểm tra, gồm exchanges/bindings/error/skipped queues. Xem deployment checklist để kiểm chứng quyền gửi/nhận.

Audit owner phải tạo/bind queue **trước khi publish/relay Gate audit**, dù consumer chưa chạy. Exchange durable không giữ event cho queue được tạo sau. Script `scripts/messaging/provision-profile-audit-topology.ps1` hiện chỉ provision **profile audit**, không tạo Gate audit queue này.


#### Áp dụng cấu hình và kiểm tra

Chọn cách chạy đang sử dụng; không cần reset database chỉ để áp dụng các giá trị `.env`:

- **Host runner:** dừng/restart User và Operations trong hai terminal; runner đọc lại `.env` mỗi lần chạy:

  ```powershell
  .\scripts\run-schema-service.ps1 -Service User
  .\scripts\run-schema-service.ps1 -Service Operation
  ```

- **Visual Studio / direct `dotnet run`:** chạy `.\setup.ps1 -SkipDatabase -SkipRestore` để sync user-secrets, rồi restart hai service. Plain `dotnet run` không tự đọc root `.env`.
- **Docker:** nếu image đã build từ source hiện tại, chạy `.\scripts\run-app-service.ps1 -Service User -NoBuild` và `.\scripts\run-app-service.ps1 -Service Operation -NoBuild` để recreate với env mới. Bỏ `-NoBuild` khi source/image chưa cập nhật. Docker Desktop Start / `docker start` không cập nhật env của container cũ.

Với Driver JWT hợp lệ, request body hợp lệ và `Idempotency-Key` mới, `POST /api/reservation-requests` dự kiến trả `202` sau khi lưu receipt/outbox; dùng cùng Account để `GET` Location trả về. Timely Allowed kết thúc tại gate finalization nói trên, không tạo booking/payment. Thiếu broker credentials sẽ gây lỗi startup; queue/quyền/relay thiếu có thể khiến authorization timeout. Kiểm tra schema, broker connection và public JWKS nếu chưa đạt bước này; không chia sẻ credentials/JWT trong báo cáo lỗi.

**Trạng thái kiểm chứng:** hướng dẫn dựa trên wiring hiện tại; build và PostgreSQL/RabbitMQ/runtime của slice vẫn **UNVERIFIED**. Chạy và ghi kết quả theo [deployment checklist](docs/04-testing/reports/SPARK-273-deployment-checklist.md); không coi service healthy hoặc response `202` là booking confirmed.

### 5.7 Dedicated Operations → Facility service JWT (reservation)

This capability is separate from Driver JWT/JWKS and `SMARTPARK_SERVICE_KEY`. UserService's private key stays in UserService. Operations signs short-lived service JWTs with its own RSA key; Facility receives only the matching public key. No custom encryption or shared signing secret is introduced.

Generate once, outside the repository (PowerShell 7; these commands are instructions, not executed by the agent):

```powershell
$reservationKeyDirectory = Join-Path $env:LOCALAPPDATA 'SmartPark/reservation-service-keys'
New-Item -ItemType Directory -Path $reservationKeyDirectory -Force | Out-Null
$reservationPrivatePath = Join-Path $reservationKeyDirectory 'operations-private.pem'
$reservationPublicPath = Join-Path $reservationKeyDirectory 'operations-public.pem'
if ((Test-Path -LiteralPath $reservationPrivatePath) -or (Test-Path -LiteralPath $reservationPublicPath)) {
    throw 'Keys already exist. Reuse them; do not rotate an active integration accidentally.'
}
$reservationRsa = [System.Security.Cryptography.RSA]::Create(3072)
try {
    [IO.File]::WriteAllText($reservationPrivatePath, $reservationRsa.ExportPkcs8PrivateKeyPem())
    [IO.File]::WriteAllText($reservationPublicPath, $reservationRsa.ExportSubjectPublicKeyInfoPem())
} finally { $reservationRsa.Dispose() }
```

If `ExportPkcs8PrivateKeyPem` is missing, check `$PSVersionTable.PSVersion`. Windows PowerShell 5.1 uses .NET Framework and lacks that API. You can run the preceding block in PowerShell 7, or use OpenSSL from Windows PowerShell. Keep the directory, path variables and existing-file check above, then replace the RSA export block with:

```powershell
$openssl = 'C:\Program Files\Git\mingw64\bin\openssl.exe'
if (!(Test-Path -LiteralPath $openssl)) {
    $openssl = (Get-Command openssl.exe -ErrorAction Stop).Source
}
& $openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:3072 -out $reservationPrivatePath
if ($LASTEXITCODE -ne 0) { throw 'Private key generation failed.' }
& $openssl pkey -in $reservationPrivatePath -pubout -out $reservationPublicPath
if ($LASTEXITCODE -ne 0) { throw 'Public key export failed.' }
```

If you already have the matching PEM pair, reuse it. For the host runner with pasted PEM text, set, for local HTTP, `SMARTPARK_RESERVATION_FACILITY_ALLOW_HTTP=true` in the private root `.env`. Leave both Facility integration key-path settings blank. Clear any stale `ReservationIntegration:OperationsPrivateKeyPath` or `ReservationIntegration:OperationsPublicKeyPath` in the corresponding Development user-secrets, because a configured path takes precedence. Keep multiline PEM text out of `.env`; the PowerShell loader reads one line at a time.

Copy the full private PEM, including its BEGIN and END lines, and use a dedicated Operations terminal:

```powershell
$env:ReservationIntegration__OperationsPrivateKeyPem = Get-Clipboard -Raw
try { ./scripts/run-schema-service.ps1 -Service Operation }
finally { Remove-Item Env:ReservationIntegration__OperationsPrivateKeyPem -ErrorAction SilentlyContinue }
```

Copy the matching public PEM and use a separate Facility terminal:

```powershell
$env:ReservationIntegration__OperationsPublicKeyPem = Get-Clipboard -Raw
try { ./scripts/run-schema-service.ps1 -Service Facility }
finally { Remove-Item Env:ReservationIntegration__OperationsPublicKeyPem -ErrorAction SilentlyContinue }
```

For Docker with pasted PEM text, use the same copy-and-start sequence with `SMARTPARK_OPERATION_FACILITY_PRIVATE_KEY_PEM` for Operations and `SMARTPARK_FACILITY_OPERATION_PUBLIC_KEY_PEM` for Facility. Run `./scripts/run-app-service.ps1 -Service Operation` or `-Service Facility` respectively, and remove the corresponding temporary environment variable afterward. For Visual Studio Development, paste into the respective project's **Manage User Secrets** JSON using `ReservationIntegration:OperationsPrivateKeyPem` or `ReservationIntegration:OperationsPublicKeyPem`. Represent line breaks as `\n` inside the JSON string, sync the feature flags through setup, then restart the project.

For host development using file paths, fill these values in your private root `.env`:

```dotenv
SMARTPARK_RESERVATION_FACILITY_ALLOW_HTTP=true
SMARTPARK_OPERATION_FACILITY_PRIVATE_KEY_PATH=C:/Users/YOUR_USER/AppData/Local/SmartPark/reservation-service-keys/operations-private.pem
SMARTPARK_FACILITY_OPERATION_PUBLIC_KEY_PATH=C:/Users/YOUR_USER/AppData/Local/SmartPark/reservation-service-keys/operations-public.pem
```

Use your actual absolute paths. Only Operations is configured with the private-key path; give the Facility teammate the public PEM only. On separate machines the public-key path is local to Facility. Run `./setup.ps1 -SkipDatabase -SkipRestore` to sync Visual Studio/direct-run user-secrets, then restart Facility and Operations. The host runner also maps these keys on startup. Existing database/broker settings remain required.

For Docker development, host file paths do not resolve inside containers. In the same PowerShell session used to invoke the app runner, supply PEM values through process environment (do not print them or paste them into Git):

```powershell
$env:SMARTPARK_OPERATION_FACILITY_PRIVATE_KEY_PEM = [IO.File]::ReadAllText($reservationPrivatePath)
$env:SMARTPARK_FACILITY_OPERATION_PUBLIC_KEY_PEM = [IO.File]::ReadAllText($reservationPublicPath)
try {
    ./scripts/run-app-service.ps1 -Service Facility
    ./scripts/run-app-service.ps1 -Service Operation
} finally {
    Remove-Item Env:SMARTPARK_OPERATION_FACILITY_PRIVATE_KEY_PEM -ErrorAction SilentlyContinue
    Remove-Item Env:SMARTPARK_FACILITY_OPERATION_PUBLIC_KEY_PEM -ErrorAction SilentlyContinue
}
```

Compose passes the private PEM only to Operations and the public PEM only to Facility. For a protected deployment prefer service-specific secret-file mounts using `ReservationIntegration__OperationsPrivateKeyPath` / `OperationsPublicKeyPath`; keep HTTP opt-in false and configure HTTPS. The local Docker network uses HTTP, so the explicit local opt-in above is necessary. Tokens are signed, not encrypted; transport protection is separate.

Accepted JWT: RS256, issuer/sub/sender `SmartParking.OperationService`, audience `SmartParking.FacilityService`, permission `reservation:facility-dependency`, 60-second lifetime, 5-second validation skew. No browser token or sender/audience header alone grants access. Rotation is coordinated: replace the Operations key and Facility trust together, restart affected hosts, and expect old tokens to fail; a multi-key rollover endpoint is not implemented.

Prepare the Facility/Operations schemas, reservation policy seed and per-site late-tolerance choice. Site/category commercial quota setup is optional for named CAR slots. Follow the [local Operations schema adoption](docs/02-architecture/database/microservices/03-parking-operations-service-db-docs.md#local-adoption-of-the-reservation-quota-schema) for existing Operations databases. Reconcile legacy cancellation history before sales.

For durable hold/availability/Facility-applied events, configure the existing Operations bus and outbox, bind consumer queues, then start the application services. Facility's committed structure outcome is already durably replayed to Operations; Operations emits the applied fact in its own outbox transaction. This does not require a second Facility bus. Unconfigured messaging prevents successful structure completion; pending synchronization must recover after configuration is restored.

See the [event/SignalR and deployment handoff](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/6b98692b29edc421a7b282823e347fb3fa79b975/docs/05-project-management/handoffs/2026-11-10-reservation-events-and-facility-integration.md). See the [current reservation owner handoff](<docs/05-project-management/handoffs/SPARK-273 — Reservation/2026-11-18-SPARK-273-reservation-owner-handoffs.md>) for reviewed admission, recovery and release gates.

## 5.8 UserService-to-OperationService parking-history JWT (SPARK-241)

The Driver parking-session history flow uses a dedicated service JWT from UserService to OperationService. It is not a feature flag and does not change the public Driver endpoint or the internal history endpoint:

- Public: `POST /api/me/parking-sessions/search` (Driver JWT).
- Internal: `POST /internal/parking-sessions/history:read` (dedicated service JWT only).
- Token: RS256; issuer, subject and sender `SmartParking.UserService`; audience `SmartParking.OperationService`; permission `parking-sessions:history:read`; 60-second lifetime; existing five-second validation clock skew.

The obsolete `ParkingHistoryIntegration:Enabled` / `ParkingHistoryIntegration__Enabled` setting must be removed from existing `.env`, user-secrets and launch configuration. Do not replace it with another toggle. Keep the existing Driver JWT private-key source and key ID unchanged. History uses separate configuration entries, while local development may intentionally point those entries at the same physical RSA key pair:

| Root `.env` entry | ASP.NET configuration | Recipient |
|---|---|---|
| `SMARTPARK_USER_OPERATIONS_PRIVATE_KEY_PATH` | `ParkingHistoryIntegration:UserServicePrivateKeyPath` | UserService only |
| `SMARTPARK_USER_OPERATIONS_PUBLIC_KEY_PATH` | `ParkingHistoryIntegration:UserServicePublicKeyPath` | OperationService only |

Both settings are independent of `SMARTPARK_JWT_PRIVATE_KEY_FILE`, `SMARTPARK_JWT_PRIVATE_KEY_PEM`, `SMARTPARK_JWT_PRIVATE_KEY_PEM_BASE64` and `SMARTPARK_JWT_KEY_ID`. There is no private-key fallback. `Services:Reservation` remains the existing OperationService URL; no new base-URL setting is required. The shared `Services:Key` remains for unrelated internal APIs and is not accepted by the parking-history authentication policy.

The existing ASP.NET settings `ParkingHistoryIntegration:UserServicePrivateKeyPem` and `ParkingHistoryIntegration:UserServicePublicKeyPem` remain supported for service-owned user-secrets/manual configuration; setup preserves these inline values. Keep the private PEM only in UserService secrets and the public PEM only in OperationService secrets. Normal Docker development uses the file paths and read-only mounts below; do not put multiline PEM text in the root `.env`.

### Arrangement A — reuse the existing local RSA pair

Preserve the current Driver JWT settings. Add the history-specific paths using the same actual existing private/public files. The paths below are format examples only; replace them with files already present in your checkout or protected local key directory.

```dotenv
# Existing Driver JWT setting — leave the value and key ID unchanged.
SMARTPARK_JWT_PRIVATE_KEY_FILE=.cache/assistant-docker/user-private.pem

# Independent parking-history configuration reusing the same physical pair.
SMARTPARK_USER_OPERATIONS_PRIVATE_KEY_PATH=.cache/assistant-docker/user-private.pem
SMARTPARK_USER_OPERATIONS_PUBLIC_KEY_PATH=.cache/assistant-docker/user-public.pem
```

If your Driver JWT uses Base64 PEM instead of `SMARTPARK_JWT_PRIVATE_KEY_FILE`, retain the Base64 setting and key ID. Do not generate another pair. If you already have the corresponding private/public files, use their paths directly. If only the private file exists, derive a new public PEM without touching the private key:

```powershell
$privatePath = 'C:\path\to\existing-user-private.pem'
$publicPath = 'C:\path\to\new-user-public.pem'
if (!(Test-Path -LiteralPath $privatePath -PathType Leaf)) { throw 'Existing private key file not found.' }
if (Test-Path -LiteralPath $publicPath) { throw 'Public output already exists; choose a new path rather than overwrite it.' }
$openssl = 'C:\Program Files\Git\mingw64\bin\openssl.exe'
if (!(Test-Path -LiteralPath $openssl)) { $openssl = (Get-Command openssl.exe -ErrorAction Stop).Source }
& $openssl pkey -in $privatePath -pubout -out $publicPath
if ($LASTEXITCODE -ne 0) { throw 'Could not derive the matching public key.' }
```

If the existing source is only `SMARTPARK_JWT_PRIVATE_KEY_PEM_BASE64`, a one-time protected local file copy is needed for the file-based history setting. This decodes the existing key; it does not generate or rotate credentials. Do not overwrite either output:

```powershell
$root = (Get-Location).Path
$settings = & (Join-Path $root 'scripts/load-env.ps1') -EnvPath (Join-Path $root '.env') -NoExport
$base64 = [string]$settings['SMARTPARK_JWT_PRIVATE_KEY_PEM_BASE64']
if ([string]::IsNullOrWhiteSpace($base64) -or $base64 -like 'replace-with-*') { throw 'No configured Base64 private key was found.' }
$keyDirectory = Join-Path $env:LOCALAPPDATA 'SmartPark/parking-history-keys'
$privatePath = Join-Path $keyDirectory 'user-service-private.pem'
$publicPath = Join-Path $keyDirectory 'user-service-public.pem'
if ((Test-Path -LiteralPath $privatePath) -or (Test-Path -LiteralPath $publicPath)) { throw 'An output file already exists; reuse it or choose new paths.' }
New-Item -ItemType Directory -Path $keyDirectory -Force | Out-Null
$pem = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($base64))
[IO.File]::WriteAllText($privatePath, $pem, [Text.UTF8Encoding]::new($false))
$openssl = 'C:\Program Files\Git\mingw64\bin\openssl.exe'
if (!(Test-Path -LiteralPath $openssl)) { $openssl = (Get-Command openssl.exe -ErrorAction Stop).Source }
& $openssl pkey -in $privatePath -pubout -out $publicPath
if ($LASTEXITCODE -ne 0) { throw 'Could not derive the matching public key.' }
```

Restrict the private file to your developer account and local administrators; never print it, commit it, or send it to OperationService. If OpenSSL is not on `PATH`, use the repository's Git-for-Windows OpenSSL installation or an approved local OpenSSL distribution. Set both new `.env` paths to these files; the Driver Base64 configuration and key ID remain unchanged.

### Arrangement B — separate history service-signing keys

For environments that require a distinct signing identity, provision a separate RSA pair through the approved local secret process and configure only the history entries:

```dotenv
# Leave the existing SMARTPARK_JWT_* values and key ID untouched.
SMARTPARK_USER_OPERATIONS_PRIVATE_KEY_PATH=C:/protected/smartpark/user-operations-private.pem
SMARTPARK_USER_OPERATIONS_PUBLIC_KEY_PATH=C:/protected/smartpark/user-operations-public.pem
```

UserService signs with the private file; OperationService validates only the matching public file. Never mount, copy or sync the private key to OperationService. A service JWT is signed, not encrypted; use the existing HTTPS/trusted-network transport protections in deployed environments. The local Compose network uses the repository's existing service transport configuration.

### Applying configuration and migrating an existing `.env`

Existing `.env` files are not merged from `.env.example`. Remove obsolete `ParkingHistoryIntegration__Enabled` or `ParkingHistoryIntegration:Enabled` entries and stale history private-key aliases stored under non-UserService user-secrets. Retain the Driver JWT settings/key ID and existing `Services:Reservation`; add or replace only the two history path entries. Relative paths resolve from the repository root for host and Docker launchers.

`.\setup.ps1 -SkipDatabase -SkipRestore` synchronizes Visual Studio/direct `dotnet run` user-secrets: the private path goes only to UserService, and the public path only to OperationService. Host runners resolve the same paths from `.env` and clear stale inherited history signing aliases:

```powershell
.\scripts\run-schema-service.ps1 -Service User
.\scripts\run-schema-service.ps1 -Service Operation
```

Docker app runners automatically validate and mount only the selected file, read-only at `/run/keys/user-operations-private.pem` or `/run/keys/user-operations-public.pem`:

```powershell
.\scripts\run-app-service.ps1 -Service User
.\scripts\run-app-service.ps1 -Service Operation
```

Use `-NoBuild` only when the images already contain the current source. To check Compose configuration without starting containers or printing rendered values:

```powershell
docker compose --project-name smartpark-app --env-file .env -f compose.app.yml -f compose.parking-history-private-key.yml config --quiet
docker compose --project-name smartpark-app --env-file .env -f compose.parking-history-public-key.yml config --quiet
```

Missing or malformed signing/trust material fails closed with an explicit history dependency/authentication error; it does not authorize an unverifiable request, return an empty success, or prevent unrelated routes from functioning. Restart/recreate only the affected services after configuration changes. These JWT and key-mount changes do not require database recreation.

## 6. Troubleshooting

### 6.1 Lỗi thường gặp — Triệu chứng → Nguyên nhân → Cách xử lý

**Setup dừng ngay ở `[1/7]`/Docker command lỗi**

- **Nguyên nhân:** Docker Desktop chưa chạy hoặc Compose không hỗ trợ `up --wait`.
- **Cách xử lý:** mở Docker Desktop, chờ engine ready; nâng Docker Desktop/Compose nếu `up` báo thiếu `--wait`.

**Lỗi `Invalid port` ở `[3/7]` hoặc DB/API không lên**

- **Nguyên nhân:** port `5441–5446`, `5035/5045/5055/5065/5068` bị chiếm.
- **Cách xử lý:** kiểm tra process đang giữ port; đổi port DB bằng `SMARTPARK_DB_*_PORT` trong `.env` (các API giữ `5035/5045/5055/5065/5068`).

**`authentication failed` khi probe DB hoặc chạy API**

- **Nguyên nhân:** password trong `.env` khác password volume PostgreSQL đã init. Đổi environment variable **không** đổi password bên trong PostgreSQL.
- **Cách xử lý:** khôi phục `SMARTPARK_DEV_PASSWORD` gốc vào `.env`; nếu không còn password và chấp nhận mất data dev thì dùng `.\setup.ps1 -RecreateDb`.

**Chạy Visual Studio/`dotnet run` báo 28P01, runner không bị**

- **Nguyên nhân:** user-secrets còn connection string password cũ.
- **Cách xử lý:** chạy lại `.\setup.ps1` để `[5/7]` đồng bộ lại user-secrets, hoặc dùng runner.

**`dotnet restore` fail ở `[7/7]`**

- **Nguyên nhân:** mạng/proxy NuGet hoặc .NET SDK sai major.
- **Cách xử lý:** kiểm tra `dotnet --version` phải là major 10 và kết nối NuGet; có thể bỏ qua bằng `-SkipRestore` nếu đã restore trước đó.

**Service không lên, nghi lỗi SQL bootstrap**

- **Cách xử lý:** xem trạng thái và log DB:

  ```powershell
  docker compose --env-file .env -f compose.schema-integration.yml ps
  docker compose --env-file .env -f compose.schema-integration.yml logs user-db facility-db operations-db
  ```

### 6.2 Xác định bước lỗi bằng progress line

Khi chạy `.\setup.ps1`, dòng `[n/7]` cuối cùng trên màn hình cho biết đúng bước đang fail; bảng bước ↔ lỗi ↔ cách fix ở [QUICK_START.md](QUICK_START.md). Thông báo setup chỉ ra bước lỗi và **không xóa dữ liệu** để khắc phục.

## 7. Advanced Options

### 7.1 Flags của `setup.ps1`

| Flag | Ý nghĩa |
| --- | --- |
| `-SkipDatabase` | Bỏ qua init DB (vẫn dựng credential) |
| `-SkipRestore` | Bỏ qua `dotnet restore` |
| `-SkipUserSecrets` | Giữ nguyên user-secrets cũ |
| `-RecreateDb` | **Phá hủy:** xóa schema volumes + init lại 6 DB (mất dữ liệu dev) |
| `-CredentialMode Team -TeamEnvPath <file>` | Dùng credential team file |
| `-SkipSonarQube` | Không khởi động SonarQube (mặc định chạy cùng setup) |
| `-NonInteractive` | Bỏ qua prompt, tự động Keep `.env` cũ |
| `-WithAiCamera` | Kiểm tra model/network, dựng 2 container AI (`ai-rest` :5001, `ai-live` :5002); chỉ build khi image thiếu hoặc có `-RebuildAi` |
| `-RebuildAi` | Cùng `-WithAiCamera`: buộc build lại image AI có cache rồi start |
| `-WithSonarQube` | **Deprecated:** SonarQube đã chạy mặc định; flag vẫn được nhận nhưng không còn tác dụng |

> **CẢNH BÁO — trước khi chạy `-RecreateDb`:** flag này xóa schema volume và làm mất toàn bộ dữ liệu dev trong 6 DB. Sao lưu trước nếu cần giữ dữ liệu.

### 7.2 Schema baseline và script legacy

- Database mới chỉ chạy SQL trong `scripts/database/microservices` (`01`–`06` theo từng service). `parking_sessions.location_scanned_at` đã nằm trong base `03b-reservation-operations-service-db.sql`; không còn overlay schema.
- Runner chỉ áp bộ file canonical này. Script legacy `05.1`–`05.12` và `integration/01–03` đã bị thay thế và bị block-list chặn bởi `apply-workflow-migrations.ps1`.
- `docker-compose.yml` (compose monolith cũ, port `5433`, container `smartparking_db`) và `scripts/database/docker-compose-smartpark.yml` **đã bị xoá** khỏi repo. Database được tạo bằng `compose.schema-integration.yml` thông qua `setup.ps1`.

### 7.3 Volume và schema verification

PostgreSQL chỉ chạy init SQL khi volume **mới hoàn toàn**. Với volume đã tồn tại, `scripts/apply-workflow-migrations.ps1` probe trạng thái DB trước khi áp script:

| Trạng thái | Hành vi |
| --- | --- |
| Schema đã đúng (sentinel có mặt) | Bỏ qua base SQL, kiểm tra các bảng bắt buộc và cột scan Operation |
| DB trống | Áp trọn bộ canonical |
| Schema cũ (có bảng cũ nhưng thiếu sentinel) | Dừng và yêu cầu `.\setup.ps1 -RecreateDb` |

Runner **không reset volume** và không chạy lại `CREATE TABLE` trên dữ liệu đang dùng. Volume đã init theo baseline mới chạy lại `.\setup.ps1` là an toàn (migration skip và chỉ verify).

**Sau khi `git pull` một branch có thay đổi SQL:** volume đã tồn tại **không** tự nhận script mới. Chạy setup/runner để kiểm tra schema; runner chỉ áp file base cho DB trống, còn DB đã khởi tạo thì chỉ verify (và có thể áp phần cập nhật User đã được giới hạn riêng). Operation cần có `parking_sessions.location_scanned_at`:

```powershell
.\setup.ps1 -SkipRestore                                        # cả 6 DB + đồng bộ user-secrets
.\scripts\apply-workflow-migrations.ps1 -Service Parking -SchemaRoot .   # hoặc chỉ một DB
```

Rebuild image app là bước **riêng** (migration không build lại service): xem [QUICK_START.md](QUICK_START.md#8-pull-branch-mới--cập-nhật-image-service-và-schema-db).

**User volume cũ thiếu `vehicles.binding_revision`:** setup dừng trước bước nâng cấp feature và chỉ rõ migration `scripts/database/migrations/20261111_user_vehicle_binding_revision.sql`. Volume mới đã có cột này trong baseline. Với volume cũ, sao lưu đúng User database, review và áp file migration đó theo quy trình SQL của nhóm rồi chạy lại setup; không reset volume để vượt qua lỗi. File chỉ thêm cột revision mặc định 1 và constraint dương, không di chuyển quyền sở hữu xe. Nếu cột có sẵn nhưng sai kiểu/nullability, migration sẽ dừng để review schema.

#### Volume cũ thiếu schema canonical

Volume tạo trước baseline mới ở trạng thái legacy — thiếu các bảng như `structure_synchronizations`, `structure_release_receipts`, `tenants`, … hoặc thiếu cột scan trong Operation. Runner sẽ dừng, không tự ALTER hay reset dữ liệu:

> **CẢNH BÁO — mất dữ liệu:** lệnh dưới đây xóa schema volumes và init lại cả 6 DB từ script canonical. Toàn bộ dữ liệu dev trong volume đó sẽ mất; sao lưu trước nếu cần giữ.

```powershell
.\setup.ps1 -RecreateDb
```

Kiểm tra bảng trên volume hiện có:

```powershell
docker compose --env-file .env -f compose.schema-integration.yml exec -T facility-db psql -U smartpark_facility -d smartpark_facility -At -c "SELECT to_regclass('structure_synchronizations') IS NOT NULL;"
docker compose --env-file .env -f compose.schema-integration.yml exec -T operations-db psql -U smartpark_operations -d smartpark_operations -At -c "SELECT to_regclass('structure_release_receipts') IS NOT NULL;"
```

Kết quả `t` nghĩa là bảng đã có; volume legacy chưa có bảng → dùng `-RecreateDb` thay vì áp tay. Với service khác, thay container/database tương ứng.

Không có thao tác xóa/reset volume trong setup (ngoại trừ khi bạn chủ động chạy `-RecreateDb`). Nếu có volume cũ mà không có password local, khôi phục `SMARTPARK_DEV_PASSWORD` gốc vào `.env`. Đổi environment variable không đổi password bên trong PostgreSQL. Sao lưu database trước khi chỉnh dữ liệu hoặc schema quan trọng.

Để dừng container và **giữ nguyên dữ liệu** (`down` không xóa volume):

```powershell
docker compose --env-file .env -f compose.schema-integration.yml down
```

### 7.4 Cập nhật `.env` — chạy lại script gì

Đổi giá trị trong `.env` không cần chạy full setup; chạy đúng đích theo bảng:

| Thay đổi | Chạy lại | Ghi chú |
| --- | --- | --- |
| Giá trị container dùng (`SMARTPARK_SERVICE_KEY`, password admin/owner/operator) | `.\scripts\run-app-service.ps1 -Service <X\|All> -NoBuild` | Container chỉ đọc env lúc tạo; Compose tự recreate service đổi config — không cần build image |
| Giá trị runner host dùng (mọi key) | Restart `.\scripts\run-schema-service.ps1 -Service X` | Runner đọc `.env` mỗi lần start |
| Visual Studio/`dotnet run` (user-secrets) | `.\setup.ps1 -SkipDatabase -SkipRestore` | Bước `[5/7]` ghi đè user-secrets lệch theo `.env` |
| Port DB `SMARTPARK_DB_*_PORT` | `.\setup.ps1 -SkipRestore` rồi restart runner | Recreate container DB với mapping port mới |
| MapTiler / AI endpoint cho FE | Sửa trực tiếp `FE/.env`, restart Vite | Setup không ghi đè `FE/.env` đã có giá trị |
| `VITE_*` FE container / port trong compose | Sửa `compose.app.yml` rồi `run-app-service.ps1 -NoBuild` | Root `.env` không được container đọc |

> **Ngoại lệ — password gắn với volume:** `SMARTPARK_DEV_PASSWORD` và password tài khoản seed chỉ áp dụng khi DB/seed được tạo lần đầu. Đổi sau đó trong `.env` không đổi giá trị trong PostgreSQL: khôi phục giá trị gốc, dùng `.\setup.ps1 -RecreateDb` (mất dữ liệu dev), hoặc `ALTER ROLE`/sửa trong DB. Container sẽ fail health; setup báo `authentication failed`.

Không chạy full `setup.ps1` cho các trường hợp trên; full setup chỉ cần khi: volume mới, `-RecreateDb`, hoặc sau khi pull code cập nhật script. Luôn start container qua `run-app-service.ps1`/`.cmd` — Docker Desktop Start / `docker start` dùng lại image và env cũ.

### 7.5 Thêm key mới vào `.env.example` và `.env`

Checklist đầy đủ ở [SmartParking_Env_Config_SKILL_v1.0.md](docs/07-skills/SmartParking_Env_Config_SKILL_v1.0.md); tóm tắt:

1. Thêm key vào `.env.example` (commit) với placeholder — không chứa secret thật.
2. Thêm giá trị thật vào `.env` local — setup **không** tự copy key mới vào `.env` đã tồn tại.
3. Wire theo consumer:
   - BE container: `environment:` trong `compose.app.yml` dạng `NewKey: ${NEW_KEY:?...}`.
   - BE host runner: tên theo chuẩn ASP.NET `Section__Key` đi qua loader theo phạm vi service; private JWT settings chỉ tới UserService. Tên `SMARTPARK_*` cần thêm mapping trong `run-schema-service.ps1`.
   - VS/user-secrets: thêm vào `$desired` bước `[5/7]` của `setup.ps1`; key optional thêm cả vào `$removable`.
   - Sinh/validate tự động: bổ sung bước `[2/7]`/`[3/7]`.
   - FE host: `FE/.env.example` (+ bước `[6/7]` nếu muốn auto-fill); FE container: `environment:` service `frontend` trong compose.
4. Kiểm chứng: PS 5.1 parse, `docker compose config --quiet`, `.\scripts\test-setup.ps1`.
5. Áp dụng theo bảng mục 7.4 và cập nhật docs khi key ảnh hưởng dev khác.

### 7.6 Tài liệu liên quan

- [QUICK_START.md](QUICK_START.md) — happy path, progress lines, known errors, flags và ports.
- [UPDATE_SCRIPT_GUIDE.md](UPDATE_SCRIPT_GUIDE.md) — cấu trúc `setup.ps1`, runner app và cách backup script local.
- [schema-integration.md](docs/02-architecture/database/schema-integration.md) — cấu trúc DB, seed demo, naming container/DB.
- [workflow-upgrades-2026-10-08.md](docs/02-architecture/database/schema-integration.md) — lịch sử workflow migration.
- [scripts/database/seeds/README.md](scripts/database/seeds/README.md) — phân biệt seed demo với seed canonical.
- [SmartParking_Env_Config_SKILL_v1.0.md](docs/07-skills/SmartParking_Env_Config_SKILL_v1.0.md) — quy tắc cập nhật `.env` và thêm key mới theo consumer.

### OperationService (đổi tên từ ReservationService)

Mã nguồn, project và namespace dùng tên OperationService. Chạy bằng -Service Operation; -Service Reservation vẫn là alias tương thích. Giữ UserSecretsId SmartParking.ReservationService.API.LocalDevelopment, các khóa ConnectionStrings:Reservation / Services:Reservation và biến SMARTPARK_*RESERVATION*. Compose dùng service/image operation-service; hostname reservation-service vẫn là network alias tương thích. Build arg là OperationService. Port API 5055, database smartpark_operations và các HTTP route giữ nguyên.

Sau khi pull, chạy dotnet restore SmartParking.slnx và dotnet build SmartParking.slnx. Với Docker, chạy scripts/run-app-service.ps1 -Service Operation để build lại image; không dùng -NoBuild cho lần đầu sau đổi tên.
# Cloudinary media configuration (SPARK-373)

Add `SMARTPARK_CLOUDINARY_CLOUD_NAME`, `SMARTPARK_CLOUDINARY_API_KEY`, `SMARTPARK_CLOUDINARY_API_SECRET` and `SMARTPARK_USER_MEDIA_ENABLED=false` manually to an existing ignored `.env`. Use development credentials from a private source; setup never generates them. Keep provider values out of frontend variables and logs. Four .NET services and both Python processes receive the shared credential; only UserService receives the activation switch.

Rerun `./setup.ps1 -SkipDatabase -SkipRestore` to synchronize changed values or remove blank/missing values from user-secrets. Restart host processes; recreate affected app containers with `./scripts/run-app-service.ps1 -Service <X|All> -NoBuild` and AI containers through the usual AI launcher. No volume reset is required. Team imports preserve conflict handling. See the [complete environment map](docs/07-skills/SmartParking_Env_Config_SKILL_v1.0.md#cloudinary-development-media-settings-spark-373) and [pending automatic-deletion work](docs/05-project-management/decision-log/2026-11-06-user-media-cleanup-deferral.md).
