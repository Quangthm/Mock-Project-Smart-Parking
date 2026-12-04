# Setup customer-demo trên máy dev khác

Chạy từ **root checkout của chính máy dev**, bằng PowerShell 7 trên .NET 10. Bộ seed tạo 10 site TP.HCM, 28 tài khoản và lịch sử nghiệp vụ theo [README](README.md). Không cần copy DB, `.env`, khóa, thư mục `outputs` hoặc đường dẫn checkout từ máy người tạo seed.

## 1. Kiểm tra công cụ và code

Checkout phải chứa `scripts/seed-customer-demo.ps1` và thư mục này. Nếu PR chưa merge, lấy branch của PR; chỉ dùng `develop` khi branch đó đã có bộ seed.

```powershell
$PSVersionTable.PSVersion
[Environment]::Version
dotnet --list-sdks
python --version
docker version
```

| Công cụ | Điều kiện |
|---|---|
| PowerShell | Script khai báo 7.5+, đồng thời runtime .NET phải từ 10; dùng PowerShell 7.6 trên .NET 10 |
| .NET SDK | 10.0.x để restore/build source |
| Python | 3.10+; không cần cài package pip cho compiler |
| Docker | Docker Desktop chạy Linux containers, Compose hỗ trợ `up --wait` |

Windows PowerShell 5.1 không chạy được seed. Cài PowerShell mới theo [Microsoft](https://learn.microsoft.com/en-us/powershell/scripting/install/install-powershell-on-windows), sau đó mở terminal mới và gọi `pwsh`:

```powershell
winget install --id Microsoft.PowerShell --source winget
pwsh
```

Kiểm tra lại hai dòng phiên bản trong shell mới. `[Environment]::Version` là runtime của PowerShell đang mở; cài SDK 10 không tự đổi runtime của PowerShell 5.1/7.5.

## 2. Chọn cách chuẩn bị DB

| Trạng thái local | Thực hiện |
|---|---|
| Máy mới, chưa có volume SmartPark | Nhánh A |
| DB có dữ liệu cần giữ | Backup và đối soát schema/policy trước; không reset hoặc replay seed để sửa dữ liệu cũ |
| DB local được phép xóa toàn bộ dữ liệu | Nhánh B; phải được người sở hữu dữ liệu đồng ý |
| Đã Apply customer-demo và đã sử dụng app | Giữ receipt; không đổi ReferenceTime hoặc Apply để reset baseline |

Các lệnh bên dưới dùng project canonical `smartpark-schema`, với 6 DB và network `smartpark-schema_default`. Đổi tên project nhưng dùng lại volume cũ không tạo target sạch. Chỉ sang bước tiếp theo khi bước trước thành công.

### Nhánh A — máy mới

```powershell
./setup.ps1 -SkipSonarQube
```

Setup chuẩn bị schema, credential local và dependency; chế độ mặc định có thể bật Assistant. Khi hoàn tất, thực hiện bước 3 để dừng tất cả app trước seed. Không chạy `seed-demo-site.ps1`, `seed-site-reservation-policy.ps1`, `seed-mvp-data.ps1` hoặc seed cũ khác trước customer-demo: policy platform có thể trùng version hoặc khoảng hiệu lực.

### Nhánh B — xóa dữ liệu 6 DB local rồi làm lại

**Bước này xóa dữ liệu User, Facility, Operations, Payment, Notification và IoT trong 6 volume `smartpark-schema_*-schema-data`.** Đây không phải reset toàn bộ Docker: Redis, RabbitMQ và network được giữ. Broker có thể còn message cũ; nếu cần một môi trường hoàn toàn mới cả broker/cache, chuẩn bị và kiểm tra topology/credential riêng trước khi mở app. Không dùng nhánh này trên DB cần giữ dữ liệu.

Dừng app/AI theo bước 3 trước, rồi chạy:

```powershell
./setup.ps1 -RecreateDb -SkipSonarQube
```

Nếu setup hỏi về `.env` đã có, chọn **Keep** để giữ credential và khóa hiện tại. Không kết hợp `-RecreateDb` với `-WithAssistant` hoặc bật AI trong bước nạp seed. Không xóa `.cache` chứa TLS/keyring để xử lý lỗi DB.

### Cấu hình tích hợp trên máy này

Seed không cấu hình app, broker hoặc nhà cung cấp. Trước khi mở app, làm theo [LOCAL-SETUP](../../../../LOCAL-SETUP.md) để có:

- JWT/JWKS User và khóa Operations → Facility/Payment cho reservation, cùng broker identity/quyền và durable bindings tương ứng.
- Cặp khóa history User → Operations: `SMARTPARK_USER_OPERATIONS_PRIVATE_KEY_PATH` và `SMARTPARK_USER_OPERATIONS_PUBLIC_KEY_PATH`. Hai path phải trỏ tới hai phía cùng cặp khóa; private key chỉ dành cho User. Xem [history JWT](../../../../LOCAL-SETUP.md#58-userservice-to-operationservice-parking-history-jwt-spark-241).
- MapTiler key cho map và cấu hình sandbox/provider nếu cần diễn tập thanh toán mới.

Máy khác dùng `.env` của chính checkout đó. Các path như `../SmartParking-246/.env` trong ghi nhận triển khai cũ là đặc thù máy tác giả. Nếu chủ động dùng `-EnvPath` ngoài checkout, đọc giới hạn đường dẫn của [README](README.md); dùng đường dẫn tuyệt đối cho history key/TLS helper mới. Không commit hoặc gửi secret trong log.

## 3. Dừng app/AI, giữ DB chạy

```powershell
./scripts/stop-app-service.ps1 -Service All
```

Xem các container còn nối vào network DB:

```powershell
docker ps --filter "network=smartpark-schema_default" --format 'table {{.Names}}\t{{.Image}}\t{{.Label "com.docker.compose.project"}}\t{{.Label "com.docker.compose.service"}}'
```

Runner chỉ chấp nhận 5 DB đích và các service `iot-db`, `redis`, `rabbitmq` thuộc đúng project `smartpark-schema`. Nếu hai container AI dưới đây tồn tại và còn chạy, dừng chúng:

```powershell
docker stop smartpark-ai-ai-rest-1 smartpark-ai-ai-live-1
```

Tên container có thể khác; đối chiếu bảng trước khi dừng. Dừng thêm backend/worker chạy từ IDE, Assistant từ project khác và kết nối DBeaver/pgAdmin tới DB đích. `-AcknowledgeMaintenance` không tự dừng container. Giữ trạng thái bảo trì cho tới khi Verify xong.

Kiểm tra policy toàn platform trên target dự định nạp mới:

```powershell
docker exec operations-db-1 psql -X -v ON_ERROR_STOP=1 -U smartpark_operations -d smartpark_operations -P pager=off -c "SELECT id, tenant_id, site_id, version, is_active, effective_from, effective_until FROM public.operational_policies ORDER BY tenant_id NULLS FIRST, site_id NULLS FIRST, version;"
```

DB canonical vừa tạo/reset phải chưa có policy. Nếu có dòng mặc định `27300000-0000-4000-8000-000000000001`, không chạy tiếp để ghi đè nó: xem mục xử lý lỗi bên dưới. SQL này chỉ đọc; việc không có policy chưa thay thế các preflight còn lại.

## 4. Build và Preview

```powershell
dotnet build SmartParking.slnx --nologo
```

Sau khi build thành công, dùng cùng cửa sổ PowerShell cho Preview, Apply và Verify:

```powershell
$t = [DateTimeOffset]::Now.ToString('O')
$out = "outputs/customer-demo-$(Get-Date -Format yyyyMMdd-HHmmssfff)"
$project = 'smartpark-schema'

./scripts/seed-customer-demo.ps1 -Mode Preview -ReferenceTime $t -OutputDirectory $out
```

Preview offline, không cần Docker/DB/password và tự tạo `outputs` cùng các thư mục cha. Không cần lấy `outputs` từ người khác. `-OutputDirectory` phải nằm trong checkout; mặc định là `outputs/customer-demo-seed`. Với lần nạp mới, thư mục riêng giúp tránh dùng nhầm receipt/hash cũ.

Đọc `preview.json` và mở CSV bằng Excel, nhất là `payment-reconciliation.csv`, `subscription-bindings.csv`, `history-bindings.csv`. Kết quả hiện tại có 10 site, 28 account, 600 booking, 600 phiên lịch sử và 12 phiên live; net collected 179.805.000 VND. Lịch sử được dịch theo ngày Việt Nam để giữ giờ và khung giá đã duyệt.

Muốn không có 12 phiên live, thêm `-WithoutLive` vào **cả ba** lệnh Preview, Apply và Verify. Không đổi switch giữa các chế độ.

## 5. Apply sau khi đọc và duyệt Preview

```powershell
$p = Get-Content "$out/preview.json" -Raw | ConvertFrom-Json -DateKind String

./scripts/seed-customer-demo.ps1 -Mode Apply -ReferenceTime $t -OutputDirectory $out -IsolatedProject $project -ApprovedPlanHash $p.planHash -AcceptReferenceLocations -AcknowledgeMaintenance
```

Script hỏi mật khẩu chung bằng SecureString; nhập mật khẩu demo đã thống nhất (8–15 ký tự, đủ hoa/thường/số/ký tự đặc biệt). Không viết password vào command history. Email demo lấy từ Preview; không gửi SMTP hoặc tạo Gmail.

Apply live yêu cầu ReferenceTime cách giờ hiện tại không quá 30 phút. Nếu chỉ Preview/preflight thất bại và chưa có phase ghi, tạo Preview mới ở `$t`/`$out` mới, đọc lại và lấy `$p` mới. Nếu có phase đã commit hoặc trạng thái chưa rõ, giữ nguyên plan/receipt và đối soát trước; không rebase để vượt guard.

Trước khi insert, runner kiểm tra toàn bộ phase, hash password và backup 5 DB. Backup mặc định ở `%LOCALAPPDATA%/SmartPark/demo-seed-backups`, ngoài repo. Không có transaction chung 5 DB: lỗi sau một phase đã commit phải đối soát bằng receipt và backup.

## 6. Verify trước khi mở app

```powershell
./scripts/seed-customer-demo.ps1 -Mode Verify -ReferenceTime $t -OutputDirectory $out -IsolatedProject $project
```

Chờ thông báo verified đủ 6 phase. Verify dùng read-only nhưng yêu cầu target bảo trì và cùng source/build/reference/switch. Giữ `receipt-<project>.json` trong `$out`; không sửa hoặc xóa receipt để vượt kiểm tra. Verify baseline có thể báo lệch sau login/booking/check-in/out vì app đã thay đổi row; đó không tự chứng minh seed bị thiếu.

## 7. Mở app và kiểm tra demo

```powershell
./scripts/run-app-service.ps1 -Service All -NoLogWindow
```

Lần đầu hoặc vừa đổi code cần build image, nên không thêm `-NoBuild`. Nếu AI đã có container từ trước và network vẫn được giữ qua `-RecreateDb`, có thể mở lại sau Verify:

```powershell
docker start smartpark-ai-ai-rest-1 smartpark-ai-ai-live-1
```

Máy mới chưa có AI dùng quy trình [AI camera](../../../../LOCAL-SETUP.md#51-ai-camera) sau khi seed/Verify hoàn tất. Đây là tùy chọn, không phải điều kiện Preview.

Mở `http://localhost:5173`, dùng mật khẩu vừa nhập:

| Role | Email |
|---|---|
| Admin | `admin.demo@smartpark.example.test` |
| Owner site chính | `owner.sgc@smartpark.example.test` |
| Operator site chính | `operator.sgc@smartpark.example.test` |
| Driver có lịch sử | `driver.01@smartpark.example.test` |
| Driver diễn tập | `driver.07@smartpark.example.test` |

Kiểm tra map có 10 site, owner/operator đúng scope, bảng giá/pass và lịch sử Driver. Site chính là Hầm xe Saigon Centre; ba slot đầu dành cho phiên live. Dùng xe 07-2 của Driver 07 và slot STANDARD còn trống để diễn tập mới. Map/3D, login và luồng booking/check-in/out/payment/refund cần kiểm tra qua app; seed/CI offline không chứng minh provider hoặc E2E thành công. Giới hạn checkout deposit và reader có trong [README](README.md#5-kiểm-tra-màn-hình-trước-demo).

## 8. Lỗi đã gặp và cách xử lý

| Thông báo/hiện tượng | Cách xử lý |
|---|---|
| PowerShell 5.1 / runtime 4.x | Mở `pwsh` bản chạy .NET 10; cài SDK không đổi shell đang mở |
| Parameter `AcknowledgeMaintenance\` không tồn tại | Bỏ dấu `\` cuối lệnh; dùng nguyên lệnh một dòng ở trên. PowerShell nối dòng bằng backtick, không phải backslash |
| `Target must be quiescent` | Liệt kê network ở bước 3, dừng container app/AI/Assistant và các DB client; không dừng DB |
| `Conflicting policy history` | Trùng version hoặc chồng thời gian trong cùng tenant/site. Với dữ liệu cần giữ, backup và đối soát riêng. Với local được phép bỏ dữ liệu, dùng nhánh B, không chạy lại seed cũ. Tắt `is_active` không xử lý được trùng version |
| `Live fixtures need a fresh explicit ReferenceTime` | Với target chưa ghi, tạo Preview/mốc mới và đọc lại hash. Không đổi mốc của fixture đã nạp |
| Schema/constraint/migration missing | Kiểm tra đúng branch và schema thật. DB mới dùng canonical setup; DB cũ cần backup/nâng cấp riêng, không tự chạy mọi SQL trong thư mục migrations |
| `Receipt belongs to another plan or target`, `Partial phase`, row changed | Giữ receipt, backup và target; đối soát trước khi tiếp tục. Không xóa receipt hoặc sửa SQL/hash để vượt guard |
| DB reset nhưng history API lỗi | Kiểm tra service JWT User → Operations và cấu hình máy này; seed không tạo trust configuration |

Các migration readiness và migration sửa 212 walk-in trong repo là công cụ opt-in cho DB cũ đã được kiểm tra, không phải bước bắt buộc cho mọi máy. Không áp migration 212 phiên lên DB mới hoặc DB khác: nó được khóa theo đúng baseline cũ.

## 9. Kiểm thử offline tùy chọn

```powershell
python -B -m unittest discover -s tests/scripts -p test_customer_demo_seed.py
./tests/scripts/seed-customer-demo.Tests.ps1
./scripts/test-reservation-key-mounts.ps1
```

Python kiểm tra dữ liệu/binding; PowerShell dùng Docker mock và calculator production, không gọi DB thật. CI Architecture hiện chạy .NET test; kết quả xanh không thay thế các bước Apply/Verify/PostgreSQL và diễn tập trên máy dev. Xem [VALIDATION](VALIDATION.md) để phân biệt bằng chứng lịch sử với kiểm chứng runtime.
