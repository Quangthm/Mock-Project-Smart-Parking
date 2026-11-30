# SP340 F01 Payment Deferred trả JSON thay vì empty 404

Finding của lượt QA ngày 30/11/2026. Bug Jira: SPARK-414 — https://mangamanagement.atlassian.net/browse/SPARK-414. Candidate PR119: 051dd30b9ac9bc34790d1e79739a6455cb5ecf1c. Trạng thái: tái hiện; chưa sửa hoặc retest. Severity và priority chờ lead triage; ticket được tạo với priority mặc định của Jira, không phải đánh giá severity đã duyệt.

## Điều kiện và thao tác

- Runtime Payment QA trên cổng 59565, tài khoản Admin QA hợp lệ, collection SPARK-340 trên candidate.
- Chạy request “Payment Admin deferred - GET -> 404” tới GET /api/v1/admin/integrations/payment.
- Chạy request “Payment Admin deferred - PUT -> 404” tới cùng route, giữ body đã có trong collection. Không dùng provider credential hoặc giao dịch thật.
- Ghi nhận HTTP status, response body, Content-Type và assertion.

## Mong đợi

Theo MVP Deferred lock: HTTP 404, body rỗng 0 byte, không có Content-Type. UI chỉ hiển thị Deferred, không mở form cấu hình.

## Thực tế

Cả GET và PUT trả HTTP 404 với Content-Type application/json; charset=utf-8. Body là envelope có success=false, code và errorCode bằng NOT_FOUND, message “The requested resource was not found.” Cả hai assertion “Payment Admin route is unavailable” lỗi vì mong đợi chuỗi rỗng nhưng nhận JSON.

## Ảnh hưởng và phân tích

Hai request FAIL cùng một finding về response contract, không phải hai root cause độc lập. Chưa có bằng chứng route cấu hình được mở lại hoặc credential bị lộ. Deferred UI/network vẫn có kết quả riêng như báo cáo.

Source inspection cho thấy pipeline runtime dùng UsePaymentApiErrorResponses/status-code middleware tạo envelope. Host của Deferred TestServer không nạp pipeline tương ứng; test PASS tại host đó không thay thế kết quả runtime.

## Bằng chứng và retest

- newman-real.json: hai execution có tên ở trên, status, Content-Type, body và lỗi assertion.
- case-classification.csv: giữ 2 FAIL.
- Retest sau bản sửa: GET và PUT đều empty 404/no Content-Type trên runtime thật; kiểm tra Deferred UI và các error response còn lại để tránh regression.
- Không đổi assertion để chấp nhận JSON nếu chưa có quyết định đổi contract được phê duyệt.
