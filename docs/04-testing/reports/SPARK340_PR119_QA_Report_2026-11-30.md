# Báo cáo kết quả kiểm thử SPARK 340

**Ngày kiểm thử:** 30/11/2026, giờ UTC+7. **Người thực hiện UI:** Tạ Ngọc Hoàng Phan. **Đối tượng:** PR #119, candidate `051dd30b9ac9bc34790d1e79739a6455cb5ecf1c`.

## Kết luận

**Chưa đủ điều kiện nghiệm thu toàn bộ phạm vi SPARK-340.** Các luồng Admin tạo/sửa draft, chặn dữ liệu sai, xung đột hai tab, kích hoạt ngay, hẹn lịch, chặn lịch trùng và mô phỏng policy đã có kết quả UI. Luồng Owner lưu/publish và Admin xem Site override đã được kiểm chứng. Hai request Payment vẫn FAIL cùng một nguyên nhân; snapshot booking và checkout UI chưa đủ điều kiện chạy. Các điểm guide khác contract phải được xác nhận trước khi chốt yêu cầu.

Báo cáo phản ánh bằng chứng đã thu thập, không phải phê duyệt release. Không thay đổi business code, assertions hoặc collection để làm kết quả PASS. Không thực hiện thanh toán/provider thật. Không cập nhật Jira, stage, commit hoặc push trong bước lập báo cáo.

## Phạm vi và môi trường

- Jira: SPARK-340; liên quan SPARK-368, SPARK-369 và SPARK-370. Test guide tại docs/04-testing/test-plans/SPARK-340-branch-verification-test-guide.md trên candidate.
- Worktree kiểm thử: C:/HOC/Mock-Project-Smart-Parking/.qa340. Frontend QA http://127.0.0.1:59573/.
- API QA: User 59535, Facility 59545, Operation 59555, Payment 59565, Notification 59568. Synthetic Demo Payment 59566 là tiến trình riêng.
- PostgreSQL QA 59440; RabbitMQ QA 59572. Không dùng database/cổng Reservation để thay thế fixture.
- Đăng nhập thực qua UserService và JWT/JWKS riêng. Kiểm thử UI ban đầu dùng trình duyệt tích hợp, sau đó Cốc Cốc để xem Network. Không kiểm thử đối chiếu đầy đủ nhiều trình duyệt.

## Kết quả tự động

| Suite backend | PASS cuối theo test duy nhất | Chưa chạy | FAIL cuối |
|---|---:|---:|---:|
| Payment | 524 | 14 | 0 |
| Operation | 139 | 39 | 0 |
| Facility | 252 | 32 | 0 |
| Notification | 271 | 0 | 0 |
| Tổng bốn suite | 1186 | 85 | 0 |

Baseline bốn suite là 1174 PASS và 97 NotExecuted. Sau đó 9 test PostgreSQL Payment và 3 test PostgreSQL Operation được chạy và PASS, khớp theo đúng testName trong TRX. Tổng cuối không cộng trùng các lần chạy. Dùng từng UnitTestResult vì summary counter notExecuted trong TRX bằng 0 nhưng vẫn tồn tại các entry NotExecuted. Những lần lỗi ban đầu được giữ trong lịch sử và không được coi là lỗi sản phẩm đã xác nhận chỉ từ kết quả đó.

Các nhóm riêng: solution build PASS; frontend build PASS; Node 56 PASS; Vitest 8 PASS theo evidence/checkpoint đã lưu. Không cộng các nhóm này vào tổng backend. Lượt lập báo cáo không chạy lại các test.

| Lý do 85 test chưa chạy theo TRX | Số test |
|---|---:|
| Cần disposable PostgreSQL Payment đã nạp schema | 11 |
| Cần disposable Operations PostgreSQL mới khởi tạo | 36 |
| Cần Operations schema và RabbitMQ vhost riêng | 2 |
| Cần DB Payment và Operations cùng restricted vhost | 1 |
| Cần cấu hình broker live test riêng | 3 |
| Cần PostgreSQL structure fixture có quyền CREATE DATABASE | 32 |

Ứng dụng đang có DB/broker không có nghĩa các test trên được phép dùng DB ứng dụng. Đây là điều kiện kiểm thử chưa đáp ứng, chưa chứng minh bug và không đủ căn cứ quy trách nhiệm thao tác tester.

## API và Newman

Inventory gốc 50 request: **37 PASS, 2 FAIL, 10 BLOCKED, 1 NOT RUN**. Lượt real identity thực thi 40 request; không cộng lượt synthetic identity trước đó vào mẫu số này. Một assertion danh sách SCHEDULED từng bị bỏ qua trước khi tạo fixture lịch. Request SCHEDULED về sau đã PASS trong case-classification.csv; giữ riêng lần skip trong lịch sử. Mục NOT RUN trong inventory: List revisions - status SCHEDULED — This scheduled-list assertion skipped before fixture creation, scheduling proved by later sequence.

Directory có bằng chứng anonymous 401, Owner/Driver 403, Adminimum 200. Hai synthetic directory tenant và một site được thêm bằng script có guard trên qa340_facility để kiểm lọc chéo và trạng thái rỗng. Chúng không đại diện cho việc tạo mới account Owner hoặc xác minh provisioning quyền sở hữu qua UserService.

## Finding F01 Payment Deferred trả JSON 404

**Trạng thái:** FAIL đã tái hiện. **Phạm vi:** GET và PUT /api/v1/admin/integrations/payment trên runtime Payment QA.

**Mong đợi:** HTTP404, body rỗng 0 byte, không Content-Type; route cấu hình Payment không hoạt động theo MVP lock.

**Thực tế:** HTTP404 kèm JSON NOT_FOUND và Content-Type application/json. Cả hai request đều thất bại assertion so sánh body với chuỗi rỗng. Hai FAIL là hai request của cùng một finding.

**Phân tích nguyên nhân:** Pipeline thực có UsePaymentApiErrorResponses và status-code middleware tạo envelope 404. Host của Deferred TestServer tests không nạp middleware tương ứng nên test PASS không chứng minh đáp ứng empty 404 trên runtime.

**Tái hiện:** Dùng runtime Payment QA 59565 và tài khoản Admin hợp lệ; chạy hai request GET và PUT có sẵn trong collection SPARK-340 tới /api/v1/admin/integrations/payment. Ghi status, body và Content-Type. Cả hai lần đều trả JSON thay cho body rỗng. Không cần giao dịch hay credential nhà cung cấp thật.

**Bằng chứng:** newman-real.json, case-classification.csv; source PaymentApiErrorExtensions và Program.cs trên candidate. Đề nghị Dev đối chiếu và sửa pipeline/test host theo contract; tester retest cả GET/PUT sau bản sửa. Bug Jira SPARK-414 đã được tạo để theo dõi F01; severity và priority cần lead triage.

## Các điểm cần xác nhận yêu cầu

| Mã theo dõi nội bộ | Chênh lệch quan sát | Xử lý cần thiết |
|---|---|---|
| D01 | Default minimum 20 nhưng bounds 25 đến 60 vẫn lưu và tồn tại sau reload; guide kỳ vọng chặn | Làm rõ điều kiện default phải thuộc bounds theo tài liệu có thẩm quyền; giữ v5 draft làm bằng chứng |
| D02 | Guide yêu cầu CLAMPED; detailed API contract và resolver từ chối override khác default vượt biên bằng 503 | Long/owner yêu cầu xác nhận hành vi chính thức; không tạo dữ liệu sai để giả lập PASS |
| D03 | Guide có Refresh Notification; UI thành công không có nút, chỉ Retry khi lỗi | Xác nhận thiếu chức năng hay guide lỗi thời |
| D04 | Guide có lọc SITE và mở chi tiết published read-only; UI scope chỉ ALL/PLATFORM, published rows không có nút Edit | Xác nhận UX/contract; ẩn Edit không tương đương đã kiểm mở form read-only |
| D05 | Empty Tenant khóa Evaluate nhưng chỉ nhắc chọn Site; không có thông báo no-sites cụ thể như guide | Ghi nhận khác biệt thông báo, không đánh PASS toàn case |
| D06 | Guide ghi 11 overridable keys, source 10; đường dẫn draft và tên bảng trong guide khác implementation | Sửa/đối chiếu tài liệu và test mapping; không chạy lệnh cleanup sai bảng |

Đây là danh sách yêu cầu cần xử lý, không mặc định mọi dòng là bug runtime đã được phê duyệt. Không gộp chúng với finding F01 khi thống kê bug.

## Kết quả UI theo yêu cầu

Phụ lục cuối báo cáo trình bày ma trận 24 case, đối chiếu với manual-ui-reconciliation.md. PASS chỉ áp dụng cho scenario đã quan sát. PARTIAL và OPEN không được chuyển thành PASS. Bằng chứng HTTP từ API không tự thay thế cho bằng chứng UI.

Các kết quả chính gồm v5 draft tạo/sửa và giữ dữ liệu hợp lệ; buffer âm/thập phân bị chặn sau Save; stale tab bị cảnh báo và Reload trả giá trị người lưu trước; v6 kích hoạt ngay, v7 hẹn 04/12/2026 lúc 20:00 và v8 trùng lịch bị từ chối. Mô phỏng05/12 trả v7, tra cứu30/11 lúc 20:00 trả v2. Site v2 sau Owner publish có 25 phút/Enabled và Admin hiển thị Site override; Reset trở về Platform v6/15 phút. Lọc chéo Tenant xóa Site cũ; Site chưa publish hiện banner và Retry.

Các phần chưa chứng minh đủ: thao tác mở form chi tiết published read-only, phân trang nhiều trang, truy cập trực tiếp khu vực Admin bằng nonadmin, toàn bộ trạng thái lỗi/loading, thực thi Retry độc lập và một số metadata catalogue. Không dùng kết quả ẩn menu để kết luận toàn bộ phân quyền đã PASS.

## Blocker B01 Snapshot booking bất biến

10 request snapshot chưa chạy đầy đủ. Collection dùng route /api/reservation-terms cũ trả 404; route hiện hành /api/reservation-quotes trả 503 RESERVATION_ADMISSION_DISABLED. Chưa provision đầy đủ admission/Saga/scheduler/outbox và settlement capabilities. Không tạo booking giả, không dùng policy history thay snapshot booking. Cần đồng bộ collection với contract đã review và cấu hình workflow QA trước retest.

## Blocker B02 Checkout và Demo trên UI

FE dùng Payment 59565, demo đang tắt/chưa đủ cấu hình auth cho workflow checkout. Synthetic Payment 59566 đã có hai order parking-fee demo PAID/transaction SUCCESS qua API, không có tiền thật. Kết quả này không chứng minh accepted booking settlement, immutable snapshot hoặc nút Demo Driver/Operator trên UI. Giữ UI scenario BLOCKED.

Map Driver hiển thị thiếu VITE_MAPTILER_API_KEY; phân loại thiếu cấu hình bản đồ QA. Không kết luận đây là regression SPARK-340. Trạng thái Online của Device Connectivity chỉ được quan sát hiển thị, chưa kiểm thiết bị thật.

## Bằng chứng và giới hạn đính kèm

- automated-final-by-test.csv:1.271 test identities, outcome baseline/final và evidence chạy lại; automated-nonpass-inventory.csv:85 test còn thiếu và lý do từng test.
- case-classification.csv và newman-real.json: inventory/API assertion thực tế.
- ui-image-source-index.csv:40 ảnh gốc đã chọn, liên kết gốc và mapping case. Các ảnh chưa được sao chép vào repo hoặc nhúng vào báo cáo; liên kết yêu cầu quyền truy cập tài khoản gốc.
- manual-ui-reconciliation.md: coverage 24 case; non-ui-handoff.md: môi trường và lịch sử non-UI. Snapshot DB cũ trước manual không được xem là dữ liệu hiện tại.

Đã lập danh mục 40 ảnh gốc. Việc tải bản sao ảnh vào gói offline bị chặn do DNS trong môi trường thực thi; báo cáo giữ liên kết ảnh gốc và không thay bằng ảnh tạo lại. Không đưa mật khẩu, token hay private key vào báo cáo. Ảnh và nhật ký chỉ được chia sẻ sau khi kiểm tra, che credential nếu có.

## Trạng thái dữ liệu và đề xuất kết thúc lượt QA

Theo ảnh cuối: Platform v6 CURRENT;v3 SCHEDULED từ 02/12 khoảng19:00 đến 04/12 lúc 20:00;v7 SCHEDULED từ 04/12 lúc 20:00;v8 DRAFT sau lỗi overlap;v5 DRAFT diagnostic hold 7/bounds 25 đến 60. Site Demo v2 ACTIVE/25 phút/Enabled. Reset chỉ đổi phạm vi mô phỏng, không hoàn tác policy.

Kết quả báo cáo là **lượt QA có FAIL và phần coverage chưa hoàn tất**, không đánh Done cho toàn task. Bước tiếp theo: Dev xử lý F01; Long xác nhận D01-D06; chuẩn bị workflow cho B01/B02; retest có mục tiêu và bổ sung ảnh gốc. Không chạy lại toàn bộ suite đã PASS nếu không có thay đổi cần kiểm chứng.

## Phụ lục ma trận kiểm thử UI

| Case | Kết quả | Bằng chứng thực tế và giới hạn |
|---|---|---|
| UI01 Catalogue | PARTIAL | Đã thấy catalogue và bảng effective đủ 14 giá trị. Chưa chụp đủ metadata và bounds từng key. Source cho phép 10 key override, guide ghi 11. |
| UI02 Tạo draft | PASS for observed scenario | Đã tạo draft v5 và các draft mới v6, v7, v8 qua UI. |
| UI03 Lưu draft | PASS for observed scenario | Draft v5 lưu hold từ 5 thành 6 và giữ sau refresh; kiểm tra hai tab sau đó lưu thành 7. |
| UI04 Bounds và default | OPEN, deviates from guide | Bounds ngược 25 đến 20 bị chặn. Bounds 25 đến 60 vẫn lưu khi default là 20, khác kỳ vọng guide; cần xác nhận contract. |
| UI05 Quan hệ thời lượng | PASS for observed scenario | Save minimum 1.500 phút với maximum 24 giờ bị chặn; có lỗi inline và modal vẫn mở. |
| UI06 Biên tolerance | PASS for observed scenario | Giá trị tolerance Admin 10 và 45 bị chặn; giá trị đã lưu 15 không bị thay đổi. |
| UI07 Số âm và thập phân | PASS for observed scenario | Save buffer -1 và 0,5 đều bị chặn. Mở lại hiển thị 0. |
| UI08 Hai tab xung đột | PASS UI conflict/reload | Hai tab cùng hold 6: A lưu 7; B lưu 8 bị cảnh báo dữ liệu cũ. Reload trả 7. Chưa chụp HTTP 409 trong bước UI. |
| UI09 Chi tiết published | PARTIAL / guide mismatch | Dòng published không có Edit hoặc Activate. Chưa mở được form chi tiết read-only như guide; Owner history là bằng chứng riêng. |
| UI10 Lịch scheduled | PASS listing only | Đã thấy v3 và v7 có khoảng hiệu lực được hẹn, không có Edit. Chưa kiểm chứng form chi tiết read-only. |
| UI11 Kích hoạt và hẹn lịch | PASS observed UI outcomes | v6 chuyển CURRENT; v2 cũ SUPERSEDED. v7 hẹn 04/12 lúc 20:00. v8 trùng mốc bị chặn và còn DRAFT. Chưa chụp dialog xác nhận hoặc HTTP. |
| UI12 Lọc và phân trang | PARTIAL | Đã thử bộ lọc DRAFT, PLATFORM và SCHEDULED ở trạng thái trước. Chưa thử nhiều trang. UI chỉ có scope ALL và PLATFORM. |
| UI13 Effective Platform | PASS observed scenario | Đã thấy đủ 14 giá trị và nguồn Platform default; buffer 0 có chú thích không đồng nghĩa disabled. |
| UI14 Directory có tên | PASS observed fixtures | Tenant và Site hiện tên cùng mã. Fixture bổ sung đã xác nhận bằng Admin API; chưa thử fixture inactive. |
| UI15 Lọc chéo và Reset | PASS observed fixtures | Chọn Site tự điền Tenant; chọn Tenant yêu cầu Site. Đổi Tenant xóa Site cũ và lọc đúng Site khác. Reset về Platform. |
| UI16 Tenant không Site | PARTIAL, wording discrepancy | Empty Tenant không có Site, Evaluate bị khóa. Thông báo chung yêu cầu chọn Site, thiếu thông báo no-sites cụ thể theo guide. |
| UI17 Site kế thừa | PASS observed scenario | Owner publish Site v2 với 25 phút và Enabled. Admin thấy Site override 25; 13 giá trị khác kế thừa Platform. Hiện Platform v6 và Site v2. |
| UI18 Chưa có policy và CLAMPED | PARTIAL / OPEN | Site mới chưa publish và Demo Site ở thời điểm trước policy đầu đều có banner, Retry, không có bảng cũ. Chưa xác nhận click Retry. CLAMPED khác contract và resolver 503. |
| UI19 Mô phỏng thời gian | PASS observed scenarios | Evaluate tương lai 05/12 trả v7; quá khứ 30/11 lúc 20:00 trả v2. Chỉ nhập thời gian chưa đổi kết quả cho đến Evaluate. Không phải snapshot booking. |
| UI20 Payment Deferred | PASS visible UI/network scenario | UI Payment chỉ có Deferred, không có credential form. Network ghi 0 request tới route Payment trong 324 request. GET và PUT API riêng vẫn FAIL. |
| UI21 Notification | PARTIAL / guide mismatch | Bốn kênh, provider, ACTIVE, Ready và Never khớp API. UI thành công không có Refresh; source chỉ có Retry lúc lỗi. Chưa kiểm gửi tin thật. |
| UI22 Owner regression | PASS observed scenarios | Owner nhập 45 bị chặn; lưu draft 25, refresh giữ. Publish Site v2/25; v1 archived vẫn 20. Chưa dùng đúng số 31 hoặc chụp dialog publish. |
| UI23 Demo checkout | BLOCKED | FE dùng Payment 59565 với Demo tắt và admission chưa đủ. API Demo parking-fee 59566 là bằng chứng riêng; chưa chứng minh checkout UI Driver hoặc Operator. |
| UI24 Quyền nonadmin | PARTIAL | Menu Owner và Driver không có System Configuration. Chưa kiểm điều hướng trực tiếp trên client; bằng chứng API 401/403 được ghi riêng. |

## Hồ sơ bàn giao

Excel master của Operation, Facility, Payment và Notification được bổ sung sheet SP340_QA_20261130 và SP340_Backend_20261130. Các sheet cũ được kiểm tra bảo toàn trước khi ghi file. Các master User và IoT không thuộc phần thay đổi báo cáo này.

Báo cáo và bảng kết quả là đầu vào để review; Jira, Git commit, PR và quyết định nghiệm thu được thực hiện ở bước riêng khi được giao.
