## Retest update — 01/12/2026 (UTC+7)

**Targeted retest PASS; SPARK-414 Fix Verified (proposed closure).** Candidate `6a169d3985bbd7494c7faf1e8de72ed215124a10`, feature PR #119. This update supersedes the historical F01 status for the retested candidate only; the 30/11 report and its outcomes below remain historical. Not a release approval.

| Check | 01/12 result |
|---|---|
| Payment Deferred tests + new regression | 40/40 PASS |
| Payment error-handling suite | 23/23 PASS |
| Targeted FE Vitest | 9/9 PASS |
| Rebuild Payment + Frontend containers | 2/2 verified, HTTP 200 |
| Newman Folder 02 GET/PUT on Docker | 2/2 PASS: HTTP 404, zero bytes, no Content-Type |
| Other Payment route | 404 JSON NOT_FOUND PASS |
| Payment UI / Network | Deferred static card, 0/312 matching requests |
| D05 Empty Tenant / valid site / reset | PASS; exact hint and disabled Evaluate, then SITE and PLATFORM results HTTP 200 |
| D01–D06 | Verified against updated guide, design, source; D05 runtime PASS |

Original run: 1186 backend PASS, 85 NotExecuted, 0 final FAIL; Newman 37 PASS / 2 FAIL / 10 BLOCKED / 1 NOT RUN. Retest is separate, not additive to historical totals. B01 stays BLOCKED (SPARK-273/U19); B02 Demo UI outside targeted scope (PR #117); 85 NotExecuted retained. D01–D04 and D06 are documentation dispositions, not fresh full runtime tests. Residual guide naming overrideBound vs bound; npm audit 10 vulnerabilities and DevTools errors/warning not investigated. Hybrid QA runtime limits apply; not full payment E2E.

Current editable Word includes both runs; four service master workbooks have dated retest sheets. Existing PDF remains the 30/11 historical snapshot (no new PDF requested). [Sanitized retest evidence](evidence/SPARK-340-Retest-20261201-6a169d3/README.md) includes API JSON and 15 image derivatives with hash mapping; full originals and raw logs retained internally.

---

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
- ui-image-source-index.csv: 40 ảnh gốc đã tải, đối chiếu với tên Library và bổ sung đường dẫn local, SHA256, chú thích; ảnh đầy đủ nằm trong original-ui-images và phụ lục ảnh của báo cáo.
- manual-ui-reconciliation.md: coverage 24 case; non-ui-handoff.md: môi trường và lịch sử non-UI. Snapshot DB cũ trước manual không được xem là dữ liệu hiện tại.

Cập nhật 01/12/2026: tester đã tải thủ công đủ 40 ảnh đã chọn sau khi gặp lỗi DNS. Các ảnh đã được push ở commit f2e2267f5d80073b9aa6ffd0bc38b7ce7900fc5e trên Draft PR #123. Phụ lục giữ toàn khung ảnh gốc, không dựng lại. Một số ảnh catalogue/create/bounds đầu lượt vẫn chưa nằm trong index; không thay đổi mức coverage.

## Trạng thái dữ liệu và đề xuất kết thúc lượt QA

Theo ảnh cuối: Platform v6 CURRENT;v3 SCHEDULED từ 02/12 khoảng19:00 đến 04/12 lúc 20:00;v7 SCHEDULED từ 04/12 lúc 20:00;v8 DRAFT sau lỗi overlap;v5 DRAFT diagnostic hold 7/bounds 25 đến 60. Site Demo v2 ACTIVE/25 phút/Enabled. Reset chỉ đổi phạm vi mô phỏng, không hoàn tác policy.

Kết quả báo cáo là **lượt QA có FAIL và phần coverage chưa hoàn tất**, không đánh Done cho toàn task. Bước tiếp theo: Dev xử lý F01; Long xác nhận D01-D06; chuẩn bị workflow cho B01/B02; retest có mục tiêu và bổ sung những ảnh đầu lượt còn thiếu. Không chạy lại toàn bộ suite đã PASS nếu không có thay đổi cần kiểm chứng.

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

Hồ sơ được nộp để review qua Draft PR #123 (SPARK-370), bug F01: SPARK-414. Jira giữ In Progress; chưa nghiệm thu. Bốn Excel master đã giữ nguyên nội dung và tham chiếu đến index ảnh được cập nhật.

## Phụ lục ảnh kiểm thử UI (01/12/2026)

Ảnh gốc đã tải và đối chiếu 40/40 mục trong index. Không tăng số ca PASS. Mỗi ảnh có đường dẫn file và diễn giải scenario; ảnh không có trong index cũ chưa được bổ sung.

1. **UI02 — [image(20261130-144310).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image.png)**: Tạo draft mới v6; danh sách hiển thị v6 DRAFT. PASS cho thao tác tạo draft, chưa phải kích hoạt.
2. **UI07 — [image(20261130-134931).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%281%29.png)**: Nhập buffer -1 rồi Save; lỗi yêu cầu giá trị không âm, form vẫn mở. PASS kịch bản chặn số âm.
3. **UI07 — [image(20261130-135001).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%282%29.png)**: Nhập buffer 0,5 rồi Save; lỗi yêu cầu số nguyên, form vẫn mở. PASS kịch bản chặn số thập phân.
4. **UI07 — [image(20261130-135034).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%283%29.png)**: Mở lại draft v5; buffer vẫn 0 và hold 6 phút. PASS cho bảo toàn giá trị sau các lần nhập sai.
5. **UI08 — [image(20261130-135317).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%284%29.png)**: Tab B thử lưu hold 8 trên dữ liệu cũ; hiển thị cảnh báo đã bị quản trị viên khác thay đổi. PASS xử lý xung đột UI; chưa chụp HTTP 409.
6. **UI08 — [image(20261130-135348).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%285%29.png)**: Bấm Reload latest state; hold hiển thị 7 phút. PASS cho tải lại dữ liệu mới sau xung đột.
7. **UI10 — [image(20261130-134632).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%286%29.png)**: Lọc SCHEDULED/PLATFORM; v3 xuất hiện với thời điểm hiệu lực đã hẹn. PASS phần danh sách; chưa xác minh form chi tiết read-only.
8. **UI11 — [image(20261130-144356).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%287%29.png)**: Kích hoạt draft v6 ngay; v6 CURRENT và v2 trước đó SUPERSEDED. PASS kết quả kích hoạt quan sát được.
9. **UI11 — [image(20261130-144521).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%288%29.png)**: Hẹn lịch v7 ngày 04/12 lúc 20:00; v7 SCHEDULED, khoảng hiệu lực v3 được điều chỉnh. PASS kịch bản hẹn lịch.
10. **UI11 — [image(20261130-145243).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%289%29.png)**: Thử kích hoạt v8 trùng mốc của v7; banner overlap, v8 còn DRAFT. PASS chặn lịch trùng; không suy diễn mã HTTP.
11. **UI12 — [image(20261130-134504).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%2810%29.png)**: Lọc DRAFT/ALL tại thời điểm kiểm thử; hiện hai draft v4/v5. PASS phần lọc trạng thái, UI12 vẫn PARTIAL.
12. **UI12 — [image(20261130-134549).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%2811%29.png)**: Mở bộ lọc scope; chỉ có ALL và PLATFORM, danh sách có 5 dòng lúc kiểm thử. PARTIAL, D04 chờ xác nhận; chưa kiểm phân trang nhiều trang.
13. **UI13 — [image(20261130-143424).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%2812%29.png)**: Xem toàn bộ bảng giá trị Platform; 14 giá trị có nguồn Platform default, buffer 0 không đồng nghĩa disabled. PASS scenario quan sát.
14. **UI15 — [image(20261130-143416).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%2813%29.png)**: Reset mô phỏng về Platform v2, tolerance 15 phút. PASS thao tác Reset; không thay đổi policy đã publish.
15. **UI15 — [image(20261130-144926).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%2814%29.png)**: Chọn Tenant Demo trước; Site còn placeholder, Evaluate bị khóa và danh sách có Demo Site. PASS phần phụ thuộc chọn Site.
16. **UI15 — [image(20261130-150158).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%2815%29.png)**: Đổi sang Other Tenant; Site cũ được xóa, dropdown chỉ có QA340 Other Site. PASS lọc chéo trên fixture quan sát.
17. **UI15 — [image(20261130-150431).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%2816%29.png)**: Reset lần cuối; scope PLATFORM, v6, tolerance 15 phút. PASS cho Reset sau các kiểm tra directory.
18. **UI16 — [image(20261130-150057).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%2817%29.png)**: Chọn Empty Tenant; không có Site, Evaluate bị khóa. PARTIAL: thông báo chung chọn Site, chưa có câu no-sites theo guide (D05).
19. **UI17 — [image(20261130-143230).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%2818%29.png)**: Admin Evaluate Demo Site sau Owner publish; Platform v2/Site v2, tolerance 25 phút. PASS scenario Site override.
20. **UI17 — [image(20261130-143346).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%2819%29.png)**: Xem bảng Site; arrival tolerance 25 phút nguồn Site override, các giá trị còn lại kế thừa Platform. PASS scenario kế thừa quan sát.
21. **UI18 — [image(20261130-145038).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%2820%29.png)**: Evaluate Demo Site tại 18:55 trước policy đầu; banner không có policy hiệu lực và nút Retry, bảng cũ không còn. PARTIAL: chưa xác minh click Retry/CLAMPED.
22. **UI18 — [image(20261130-145110).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%2821%29.png)**: Evaluate lại thời điểm hiện tại; Platform v6/Site v2 và tolerance 25 phút. PASS bước hồi phục mô phỏng; không chứng minh Retry hoặc CLAMPED.
23. **UI18 — [image(20261130-150228).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%2822%29.png)**: Evaluate Site mới chưa publish policy; banner không có policy và Retry, không hiển thị bảng cũ. PASS nhánh no-policy; UI18 vẫn PARTIAL/OPEN.
24. **UI19 — [image(20261130-134741).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%2823%29.png)**: Evaluate thời điểm tương lai 03/12 lúc 20:00; trả Platform v3 theo lịch cũ. PASS scenario thời gian; không phải snapshot booking.
25. **UI19 — [image(20261130-134831).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%2824%29.png)**: Xóa thời gian rồi Evaluate; trở lại Platform v2 tại thời điểm chạy. PASS scenario hiện tại.
26. **UI19 — [image(20261130-144619).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%2825%29.png)**: Nhập thời điểm tương lai nhưng chưa Evaluate; kết quả cũ v6 vẫn hiển thị. Bằng chứng trạng thái trước thao tác, không tính PASS độc lập.
27. **UI19 — [image(20261130-144629).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%2826%29.png)**: Sau Evaluate thời điểm tương lai 05/12 lúc 20:00; kết quả v7. PASS mô phỏng lịch tương lai.
28. **UI19 — [image(20261130-144745).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%2827%29.png)**: Evaluate 30/11 lúc 20:00; trả Platform v2 lịch sử. PASS scenario lịch sử, không chứng minh immutable booking snapshot.
29. **UI20 — [image(20261130-133951).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%2828%29.png)**: Mở Integrations và lọc Network route Payment; không có request phù hợp trong log 324 request, card Deferred không có form. PASS UI quan sát; API GET/PUT vẫn FAIL SPARK-414.
30. **UI21 — [image(20261130-134201).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%2829%29.png)**: Xem Notification Channels và response Network: EMAIL/SMS/PUSH/IN_APP, trạng thái ACTIVE/Ready/Never. PARTIAL: thiếu Refresh theo guide, chưa kiểm gửi thật.
31. **UI22 — [image(20261130-142507).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%2830%29.png)**: Owner mở Policies của Demo Site; current 20 phút, giới hạn 15–30 và chưa có draft. Bằng chứng baseline UI22.
32. **UI22 — [image(20261130-142540).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%2831%29.png)**: Owner nhập 45 phút rồi Save; lỗi giới hạn 15–30, Unsaved changes. PASS kịch bản vượt max; không phải giá trị 31 chính xác trong guide.
33. **UI22 — [image(20261130-142614).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%2832%29.png)**: Lưu draft hợp lệ 25 phút; Draft v2 nhưng current v1 vẫn 20 phút. PASS tách draft và active.
34. **UI22 — [image(20261130-142658).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%2833%29.png)**: Mở Version history khi draft v2 chưa publish; lịch sử chỉ có published v1. Bằng chứng trạng thái trước publish.
35. **UI22 — [image(20261130-142726).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%2834%29.png)**: Mở giá trị lịch sử v1; tolerance 20 phút. Bằng chứng baseline trước publish.
36. **UI22 — [image(20261130-142915).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%2835%29.png)**: Sau refresh, draft 25 phút còn nguyên và current 20 phút. PASS lưu bền draft quan sát được.
37. **UI22 — [image(20261130-143005).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%2836%29.png)**: Publish Site v2; current 25 phút, v1 lịch sử vẫn 20 phút. PASS kết quả publish; dialog xác nhận chưa được chụp.
38. **UI22 — [image(20261130-143128).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%2837%29.png)**: Reload sau publish; current v2/25 phút và v1 Archived. PASS lưu bền policy đã publish.
39. **UI24 — [image(20261130-135508).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%2838%29.png)**: Đăng nhập Owner; menu không có System Configuration. PARTIAL: chưa thử điều hướng trực tiếp đến URL Admin.
40. **UI24 — [image(20261130-143845).png](evidence/SPARK-340-QA-20261130/run-051dd30-real/original-ui-images/image%20%2839%29.png)**: Đăng nhập Driver; menu không có System Configuration. PARTIAL về phân quyền UI; bản đồ báo thiếu MapTiler API key, blocker cấu hình.
