# CUSTOMER-DEMO-V1

Dev trên máy khác đọc **[SETUP.md](SETUP.md)** để chọn nhánh máy mới, giữ dữ liệu hoặc reset DB local, rồi thực hiện Preview → Apply → Verify. Hướng dẫn có yêu cầu PowerShell/.NET, xử lý container AI và policy mặc định xung đột; không cần copy `outputs` hoặc cấu hình riêng của máy tác giả.

Bộ seed local theo kế hoạch/Excel ngày 03-12-2026. Chạy từ root repository bằng PowerShell 7.5+ trên .NET 10 và Python 3.10+; dùng dependency đã restore của project, không cần pip/npm/package mới.

## Phạm vi dữ liệu

| Dữ liệu | Số lượng |
|---|---:|
| Site TP.HCM | 10: 5 underground (`basement`), 5 outdoor |
| Site chính | Hầm xe Saigon Centre |
| Owner / Operator / Driver / Admin | 10 / 10 / 7 / 1 |
| Xe CAR / slot / backup | 21 / 480 / 30 |
| Booking / phiên đỗ đã đóng | 600 / 600, mỗi site 60 dòng mỗi loại |
| Payment order / invoice / collection thành công | 1.300 / 1.250 / 1.250 |
| Refund đã đóng | 200, có refund transaction riêng |
| Monthly purchase / entitlement | 140, gồm kỳ quá hạn và kỳ còn hiệu lực |
| Tariff / policy / plan / financial revision | 100 / 110 / 100 / 100 |
| Ca vận hành | 1.000: 10 loại × 10 ca/site |
| Central audit / driver IN_APP | 5.730 / 300 |
| Phiên đang đỗ để diễn tập | 12, bỏ bằng `-WithoutLive` |

Ca vận hành có maintenance đã kết thúc, emergency đã release, đổi loại slot rồi hoàn nguyên, backup tăng rồi hoàn nguyên, incident và status history, violation, override có allocation trước/sau, conflict recovery, fine đã thu, appeal và refund, support có trao đổi. Owner/operator được nối với user/account và site đúng scope. Admin có approval và policy publication history. Các bảng inbox/outbox, session token, OTP, SMTP, webhook và signing proof không được seed.

Đây là lịch sử nghiệp vụ **tổng hợp cho demo local**, không phải giao dịch thật hoặc cấu hình bãi thực tế đã khảo sát. Tên/địa chỉ tham chiếu theo workbook; tọa độ là pin điểm đến chưa xác minh cổng vào. Mỗi model có 48 ô theo GLB trong repo. Email dùng miền `smartpark.example.test`, tài khoản được kích hoạt local, không tạo Gmail hoặc gửi email.

## 1. Preview offline

### Binding history theo develop ngày 04/12/2026

Phiên có reservation giữ account của reservation. **200 phiên walk-in lịch sử và 12 phiên live để `parking_sessions.account_id = null`** theo contract history hiện tại; driver được xác định từ biển số/loại xe và thời kỳ đăng ký trong UserService. Compiler kiểm tra thời điểm vào nằm sau đăng ký, trước thời điểm xóa nếu có, và không có ownership đăng ký giao nhau với account khác.

Account trên payment order, invoice, fine và appeal vẫn giữ nguyên. Refund nối về đúng collection/order/appeal; nó không có cột account riêng. Không suy ra chủ tiền từ session account nullable và không sửa account của chứng từ tài chính để làm cho history hiện đủ dòng.

Preview có thêm `history-bindings.csv` (binding mong đợi của từng phiên với driver/xe/thời kỳ đăng ký) và `history-contract.json` (dữ liệu fixture phục vụ test reader thật, không có password/token). Frozen manifest/provenance gốc không đổi; khác biệt nằm ở compiler và được thể hiện trong Preview/hash mới.

Đây là bản sửa cho dữ liệu **chuẩn bị nạp mới**. DB đã Apply bản cũ có 212 session khác baseline mới; runner sẽ từ chối ghi đè theo thiết kế. Không thay receipt, đổi timestamp hoặc dùng Apply để patch DB đang có người dùng thao tác. Việc đối soát/patch DB cũ cần một bước triển khai riêng.

```powershell
dotnet build SmartParking.slnx --nologo

# Bản cố định để đối chiếu Excel (03-12-2026 00:00 giờ Việt Nam):
./scripts/seed-customer-demo.ps1 -Mode Preview

# Khi chuẩn bị diễn tập, cố định một mốc mới và lưu lại để dùng cho cả 3 chế độ:
$t = [DateTimeOffset]::Now.ToString('O')
$out = 'outputs/customer-demo-rehearsal'
./scripts/seed-customer-demo.ps1 -Mode Preview -ReferenceTime $t -OutputDirectory $out
```

Preview không dùng Docker, DB, password hoặc mạng. Lịch sử được dịch theo **số ngày lịch Việt Nam** giữa ngày `$t` và ngày gốc: giữ nguyên giờ/phút và khung giá ngày/đêm đã duyệt. Phiên live và allocation live vẫn tính từ **thời điểm `$t` chính xác**, không làm tròn về đầu ngày. Các tháng pass được tính theo tháng lịch, chặn ngày cuối tháng khi cần (31/01 → 28 hoặc 29/02). Preview công khai cách dịch trong `historyRebase`.

Ngày trong manifest gốc là **giờ Việt Nam bị gắn hậu tố Z bởi Excel builder**, compiler chuyển một lần sang UTC; không import trực tiếp các chuỗi này vào DB. PowerShell giữ JSON date dưới dạng string để bảo toàn offset. Cách rebase theo ngày lịch đã sửa lỗi cũ làm 180 booking chuyển sang giá đêm khi Preview vào buổi sáng. Guard đối chiếu giá thật vẫn được giữ; không sửa tiền manifest để vượt kiểm tra.

Đọc `preview.json`: số lượng từng bảng, tài khoản, site, phiên đang đỗ, tổng tiền, giới hạn và `planHash`. Mở các file CSV bằng Excel:

- `payment-reconciliation.csv`: 1.300 order, gross, deposit deduction, due, account/site/reference.
- `pricing-adjustments.csv`: chênh lệch so với Excel do calculator thật tại cutoff checkout trước exit 2 phút.
- `subscription-bindings.csv`: 140 entitlement dùng cùng ID với purchase request theo reader hiện tại.
- `onboarding-bindings.csv`: 10 tenant/app/site dùng cùng ID theo `PublicationEvidenceHandler`; ID tenant đề xuất trong workbook được giữ để đối chiếu.
- `unpaid-deposits.csv`: 50 booking EXPIRED có số tiền **yêu cầu** đặt trước; không có collection. Cột deposit bằng 0 trong Excel gốc là số đã thu.
- `operation-timelines.csv`: incident/violation/override nằm trong phiên; fine kết thúc khi payment được ghi nhận.
- `structure-transitions.csv`: đổi slot type sang VIP rồi trả về loại GLB gốc; backup 3 → 4 → 3. Có audit hai bước; không tạo lịch sử owner sửa geometry/features vì API cấm thao tác đó.
- `refund-timelines.csv`: refund appeal thực hiện sau thời điểm chấp nhận appeal.

Production calculator cho net **179.805.000 VND**, giảm **237.000 VND** ở 237 checkout so với đề xuất Excel 180.042.000 VND. Script không sửa workbook gốc và không âm thầm giữ số tiền không khớp cutoff. Với source/tariff hiện tại, rebase theo ngày lịch giữ nguyên giờ lịch sử và số tiền; vẫn phải đọc lại Preview/hash vì ngày hiệu lực, kỳ pass, fingerprint và giờ live thay đổi. Bản đã kiểm chứng ngày 04/12/2026 nằm tại `outputs/customer-demo-calendar-rebase-20261204/current/preview.json`; Preview là bằng chứng tại mốc của nó, cần tạo lại khi mốc live đã quá hạn.

`provenance.json` lưu SHA256 workbook và manifest. Manifest đóng băng là input; sửa Excel sau đó **không tự thay đổi seed**. Nếu sửa dữ liệu nghiệp vụ trong workbook, cần đối chiếu/cập nhật manifest và provenance rồi Preview lại. Không sửa generated SQL. Runner đối chiếu hash SQL với bản Preview trước khi thực thi.

## 2. Điều kiện DB đích

Chỉ dùng project Docker Compose local chạy PostgreSQL 16 alpine theo `compose.schema-integration.yml`, volume riêng và port bind localhost. Cần đủ 5 DB: user, facility, payment, operations, notification. Runner kiểm tra project/service labels, image, volume owner, shared volume, container ID, DB identity, schema columns, discovery triggers và policy overlap. Không đọc `.env`, Docker `Config.Env` hoặc in connection string.

Apply/Verify cần cửa sổ bảo trì: các API/worker/client DB phải ngừng truy cập target. Người vận hành tự chuẩn bị trạng thái này; script không start/stop container/app. Các DB cùng network có app đang chạy sẽ bị từ chối. Không dùng runner để sửa migration thiếu.

Đặc biệt: fixture có 10 revision policy **toàn platform**. Nếu DB đã có policy mặc định hoặc seed khác trùng version/khoảng hiệu lực, preflight sẽ dừng **trước khi ghi bất kỳ phase nào**. Dùng bản Compose/volume riêng đã provision đúng schema và policy history tương thích; không xóa/ghi đè policy hiện có để vượt kiểm tra. Tên project khác chưa đủ nếu vẫn mount volume cũ. File Compose hiện có tên container cố định cho một số service; người vận hành phải xử lý tách môi trường theo quy trình local của mình.

## 3. Apply có chủ đích

Sau khi đọc Preview, chọn đúng project đã chuẩn bị và giữ nguyên `$t`, `$out`. Lệnh này ghi dữ liệu nên chỉ chạy khi đã sẵn sàng:

```powershell
$p = Get-Content "$out/preview.json" -Raw | ConvertFrom-Json -DateKind String
$project = 'TEN_PROJECT_COMPOSE_LOCAL_CUA_BAN' # thay bằng tên project thực tế, chữ thường
./scripts/seed-customer-demo.ps1 -Mode Apply `
  -ReferenceTime $t -OutputDirectory $out -IsolatedProject $project `
  -ApprovedPlanHash $p.planHash -AcceptReferenceLocations -AcknowledgeMaintenance
```

Runner hỏi password bằng SecureString (8–15 ký tự, đủ chữ hoa/thường/số/ký tự đặc biệt), hash BCrypt cost 12 riêng từng tài khoản. Password/hash thật không được ghi vào report hoặc generated SQL. Có thể truyền `-FixturePassword (Read-Host -AsSecureString)`; không đưa password dạng text vào command history. Mật khẩu demo dùng chung, danh sách email ở `preview.json`.

Trước lần ghi đầu, runner `pg_dump -Fc` cả 5 DB, kiểm tra exit code/file và lưu checksum. Mặc định backup ở `%LOCALAPPDATA%/SmartPark/demo-seed-backups/...`, bên ngoài repo vì dump chứa dữ liệu riêng và password hash. Có thể chỉ định `-BackupDirectory` ngoài repository. Không tự restore/drop/reset DB.

Live Apply yêu cầu `$t` cách giờ hiện tại tối đa 30 phút. Nếu đã quá hạn, tạo Preview ở mốc mới trên target chưa có fixture. Không rebase một fixture đã nạp bằng cách ghi đè nó. Với `-WithoutLive`, dùng cùng switch ở Preview, Apply và Verify; không có 12 phiên/slot đang chiếm dụng.

Thứ tự commit: User → Facility foundation → Payment → Operations → Notification/Audit → Facility publication. Mỗi phase là một transaction; **không có transaction chung 5 DB**. Khóa bảng, timeout, preflight toàn bộ phase và trạng thái bảo trì giảm rủi ro; lỗi commit sau vẫn có thể để lại phase trước đã commit. Publication luôn cuối.

## 4. Verify và chạy lại

```powershell
./scripts/seed-customer-demo.ps1 -Mode Verify `
  -ReferenceTime $t -OutputDirectory $out -IsolatedProject $project
```

Verify dùng `BEGIN READ ONLY`, không tạo temp table/function, không ghi business row hoặc phát message. Cần cùng reference/source build/switch và trạng thái bảo trì. Nó so sánh các cột fixture đã khai báo, các binding, trạng thái và mốc thời gian; không chứng minh mọi row ngoài fixture hay nghiệp vụ UI đều đúng. Password hash được giữ nguyên và loại khỏi so sánh; Verify không kiểm tra password đăng nhập.

Apply lại bản y hệt sẽ bỏ qua mọi insert nếu tất cả phase khớp. Không UPDATE/DELETE/TRUNCATE hoặc repair row thiếu. Nếu booking, slot, account, publication… đã tiến triển sau diễn tập, runner sẽ dừng để giữ nguyên dữ liệu. Đây là kiểm tra baseline seed, không phải thao tác reset môi trường demo.

Giữ `receipt-<project>.json` cùng `$out`. Receipt ghi container ID/hash/phase/backup, không có password. Partial cross-service chỉ được tiếp tục khi có receipt khớp và các phase đã ghi vẫn EXACT; phase chưa thử còn FRESH. Thiếu row trong phase, mất publication từng commit, đổi container/plan hoặc commit không xác định đều cần đối soát, không tự chèn lại. Khi lỗi, giữ receipt và backup. Một phase `unknown` nhưng DB EXACT có thể xác nhận ở lần chạy kế; nếu vẫn FRESH thì dừng. Không xóa receipt để vượt bảo vệ.

## 5. Kiểm tra màn hình trước demo

`pricing-bindings.json` giữ danh sách map site/tenant cho phiên bản runtime cũ. Develop ngày 04/12 truyền scope site/tenant trong request discovery; không cần nhập mapping legacy này để cấp giá. Runner không sửa/restart runtime.

API history mới đi từ Driver → UserService → Operations và cần cấu hình ký service JWT riêng. Đối chiếu `docs/03-design/api/driver-parking-history-api-design.md`: `SMARTPARK_USER_OPERATIONS_PRIVATE_KEY_PATH` dành cho User và `SMARTPARK_USER_OPERATIONS_PUBLIC_KEY_PATH` dành cho Operations, trỏ đến hai phía của cùng RSA keypair (ít nhất 2048 bit). App runner chọn overlay read-only theo service; không chuyển private key sang Operations. Với `-EnvPath` ở checkout khác, dùng **đường dẫn tuyệt đối** cho hai file mới để tránh giải relative path theo checkout code. Seed không sinh khóa hoặc cập nhật env/container. Thiếu trust configuration vẫn có thể làm history API lỗi dù fixture đúng.

Đăng nhập từng role; kiểm tra 10 pin/site trên map, cả hai model và slot exact, owner/operator scope. Driver DRV-07 có xe `VEH-07-2` để diễn tập booking/pass mới ở site chính. Ba slot đầu của Saigon Centre là phiên LIVE; dùng slot STANDARD chưa bị chiếm dụng để booking mới. Phiên LIVE-SGC-02 dùng xe có monthly coverage. Chỉ tạo quote/order/provider result mới qua luồng app thật ở chế độ thanh toán local/sandbox đã cấu hình.

Những điểm không được giải quyết bằng seed:

- Checkout hiện bỏ `DepositAmount` khi gọi Payment (`CheckoutPaymentClient.PrepareAsync`). Lịch sử seed trừ deposit đúng không sửa được check-out mới có booking; cần task sửa nghiệp vụ riêng.
- API own-pass hiện chỉ hiển thị active/pending; emergency reader chỉ lấy restriction active. Row expired/released vẫn có DB/audit history, nhưng không tự xuất hiện ở mọi màn hình.
- Purchase validator hiện hỗ trợ MONTHLY. Không seed YEARLY/trộn product không chạy được.
- Booking history này dùng nhánh **legacy terms được schema hỗ trợ**, có request ID, terms và snapshot; không tạo quote binding/payOS verification/signing proof giả. Nó không thay thế kiểm tra booking mới qua canonical reviewed-quote flow.
- Map/3D, publication sau profile edit, actual booking/check-in/out/payment/refund và login phải diễn tập với app. Kiểm tra offline chưa chứng minh chạy E2E thành công.

## Kiểm thử offline

```powershell
python -B -m unittest discover -s tests/scripts -p test_customer_demo_seed.py -v
./tests/scripts/seed-customer-demo.Tests.ps1

# Sau Preview, kiểm tra chính fixture đó bằng repository history thật trên EF InMemory:
$env:SMARTPARK_CUSTOMER_DEMO_HISTORY_FIXTURE = (Resolve-Path "$out/history-contract.json").Path
dotnet test tests/Services/SmartParking.OperationService.Tests/SmartParking.OperationService.Tests.csproj `
  --no-build --no-restore --filter 'FullyQualifiedName~CustomerDemoHistoryCompatibilityTests'
Remove-Item Env:SMARTPARK_CUSTOMER_DEMO_HISTORY_FIXTURE
```

Python kiểm tra graph/schema/FK/timeline/arithmetic và các tình huống sai binding/overlap/refund/SQL. PowerShell dùng Docker mock trong bộ nhớ, kiểm tra approval, receipt, target identity và golden cases của calculator production. Không có Docker/DB call trong hai bộ test này. Apply/Verify trên PostgreSQL, fault/replay giữa các DB, backup restore và browser/API rehearsal cần kiểm chứng riêng trên target được phép.

Hai test `CustomerDemoHistoryCompatibilityTests` chỉ chạy khi biến fixture ở trên được đặt, nếu thiếu sẽ ghi SKIPPED. Chúng dùng toàn bộ 600 hoặc 612 phiên do compiler xuất và `ParkingSessionRepository.ListInternalHistoryAsync` thật: đủ phiên cho 7 driver, không trùng giữa driver, đúng phân loại/status, và walk-in bị loại nếu sai biển số hoặc thời kỳ đăng ký. Đây là EF InMemory, không chứng minh PostgreSQL translation hoặc service JWT/API/browser đang hoạt động.

## Lần triển khai local 03–04/12/2026

### Correction trên DB hiện có — 04/12/2026

Đã áp dụng migration riêng `scripts/database/migrations/20261204_customer_demo_walkin_account_alignment.sql` sau khi người dùng duyệt. Kiểm tra DB thực xác nhận `parking_sessions.account_id` vẫn là UUID nullable; không sửa schema. Commit lúc 08:46:11 Việt Nam cập nhật đúng 212 account fields của walk-in, giữ nguyên toàn bộ thời gian, chứng từ tài chính và 14 site records hiện có.

Đã backup 5 DB khi quiescent trước/sau; đối chiếu đầy đủ 123 bảng public và sequence values chỉ có 212 field đã duyệt thay đổi. Hai test production repository với fixture trích từ DB sau commit nhận đủ 612 phiên thuộc đúng 7 driver. Toàn bộ 9 app/AI clients đã chạy trước bảo trì được khởi động lại; health API/frontend và discovery 10 site đều pass. Chi tiết/receipt/checksum tại `outputs/customer-demo-db-load-20261204/RESULT.md`.

Correction không rebase lịch sử đã nạp, không đổi mật khẩu, không rebuild images hoặc tự cấu hình history JWT. Original seed receipt giữ nguyên; full baseline Verify/Apply không phải cách reset dữ liệu sau correction.

### Lần Apply và cấu hình ban đầu

Người dùng đã duyệt **nâng cấp DB hiện tại sau backup**. Đã áp dụng migration User `20261129_user_admin_access_and_drop_permissions.sql` và ba migration readiness ngày 03/12 cho Operations/Payment/Notification. Migration User có bước bỏ permissions cũ đã được duyệt riêng. Không reset DB hoặc volume. Backup trước nâng cấp và trước seed nằm ngoài repo; đường dẫn/checksum tại `outputs/customer-demo-db-diagnostics/` và receipt seed.

Seed đã Apply/Verify thành công trên `smartpark-schema`; mốc cố định `2026-12-03T16:55:33Z` (23:55:33 giờ Việt Nam). Bản triển khai tại `outputs/customer-demo-final-apply/preview.json`, hash `e511e4648cd719424f3cceb42e3e47a7a1a7f395c17c43fc3d642cdc3a794e3d`. Receipt ghi đủ 6 phase committed và `completed=true`.

Code/image chạy từ checkout `SmartParking-238`; cấu hình runtime đang dùng file `.env` cũ tại checkout `SmartParking-246` để giữ JWT và credential hiện có, không nhân bản chúng. App runner có thêm tùy chọn `-EnvPath`; đường dẫn key/certificate tương đối được giải theo thư mục của file env, còn Compose/build context vẫn thuộc checkout code hiện tại.

Chạy lại ứng dụng từ root checkout này:

```powershell
./scripts/run-app-service.ps1 -Service All -NoBuild -NoLogWindow -EnvPath '../SmartParking-246/.env'
```

Không dùng `.env` chưa đầy đủ của checkout này để recreate stack đã cấu hình. Giữ nguyên thư mục TLS/discovery/keyring local do initializer tạo. Khi Assistant đã lưu credential/chat, các lần chạy setup tiếp theo yêu cầu xác nhận dùng đúng certificate/keyring gốc theo hướng dẫn của setup; không tạo keyring mới để vượt guard.

Truy cập frontend `http://localhost:5173`. Email demo:

| Role | Email |
|---|---|
| Admin | `admin.demo@smartpark.example.test` |
| Owner Saigon Centre | `owner.sgc@smartpark.example.test` |
| Operator Saigon Centre | `operator.sgc@smartpark.example.test` |
| Driver có lịch sử | `driver.01@smartpark.example.test` |
| Driver diễn tập với xe 07-2 | `driver.07@smartpark.example.test` |

Mật khẩu chung là mật khẩu người dùng đã chỉ định trong chat; không lưu giá trị trong tài liệu/report. Danh sách đủ 28 account ở Preview.

Đã kiểm tra thực: đăng nhập cả 4 role; history booking/pass/invoice/notification; owner publication evidence và pass-plan management; operator tickets/incidents/audit/notifications; pass offer của cả 10 site; fresh price preview và canonical reviewed quote (không submit booking/order/collection). Discovery có lần đầu timeout lúc cold start, sau warm-up trả đủ 10 site, field status fresh và giá/khả dụng. Saigon Centre trả 42 chỗ khả dụng đúng 48 − 3 backup − 3 occupied. Frontend production build đã pass trong container.

Các file `*smoke*.json` dưới `outputs/customer-demo-final-apply/` chỉ chứa trạng thái/count/scope, không chứa token. Receipt seed là bằng chứng tại thời điểm Apply, không phải yêu cầu reset sau mỗi lần test. Sau khi app đã thao tác dữ liệu, không Apply lại để phục hồi baseline. Container DB có thể được recreate nhưng volume vẫn nguyên; khi đó receipt ban đầu giữ ID container lịch sử và Apply lại sẽ từ chối target mới theo thiết kế.

Assistant service đã khởi động với TLS/User/search reads; provider chat chưa được kiểm chứng hoặc cấp mới bằng bước seed. Cấu hình provider trong màn hình quản trị nếu cần chat sinh nội dung. Lỗi checkout deposit và các giới hạn reader nêu ở trên vẫn thuộc task nghiệp vụ riêng. Chưa xác nhận toàn bộ UI/3D hoặc check-in/out/payment/refund E2E.

Đã recreate cả 6 DB, Redis và RabbitMQ bằng Compose hiện tại và giữ nguyên named volumes; cả 8 container hạ tầng healthy. Cùng 7 app (gồm Assistant) và 2 AI nhận diện, tổng cộng **17 container SmartPark đang chạy**. AI Live `/health` trả 200; AI upload/live đều qua TCP healthcheck; inference ảnh/video chưa được thử. Frontend trả 200; Assistant live endpoint trả 204 theo contract.

Verify baseline chạy lại sau smoke login đã dừng đúng thiết kế ở User phase: chỉ `users.updated_at` của 5 tài khoản đăng nhập đổi. Đã đối chiếu field-only với nguồn `LoginCommandHandler` (successful login gán `ModifiedOn=now`), không sửa timestamp về giá trị seed. Đây không phải xác nhận một lần Verify đầy đủ sau các thao tác runtime. Receipt Apply + Verify ban đầu vẫn được giữ. Kết quả readiness cuối và 10 site với giá/khả dụng tại `outputs/customer-demo-final-apply/deployment-readiness.json`; inventory tại `container-readiness.json`.
