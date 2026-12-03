# Booking guide — bản nháp sửa C-D14

Ngày: 01/12/2026. **DRAFT — chưa publish, chưa phải corpus runtime.**
Chờ Operations / Payment / Facility duyệt phần thuộc quyền sở hữu; sau đó thực hiện quy trình publication/version/manifest/hash hiện có. Không sửa publication 0.4.1.

## Nội dung tiếng Việt đề xuất

1. Đăng nhập tài khoản Driver, tìm bãi phù hợp và chọn xe ô tô của bạn. Kết quả tìm kiếm chỉ để tham khảo, không giữ sức chứa hoặc bảo đảm vào bãi.
2. Chọn một ô CAR cụ thể từ danh sách ô thực tế do backend cung cấp và nhập giờ bắt đầu/kết thúc. Bãi/khu vực phục vụ khám phá và điều hướng; không phải chế độ đặt theo khu vực hoặc sức chứa.
3. Xem quote mới và điều khoản trên form. Offer dùng `QuoteId` bất biến; không dùng `QuoteVersion`. Giá/ước tính trên kết quả tìm bãi không phải quote đặt chỗ.
4. Kiểm tra xe, ô, thời gian và số tiền cọc trước khi chủ động xác nhận trên form. Backend quyết định khả năng nhận đặt chỗ và các kiểm tra nghiệp vụ.
5. Tiền cọc của offer, không phải tổng giá, quyết định việc giữ chỗ chờ thanh toán. Nếu có cọc phải thanh toán, làm theo hạn và trạng thái thực tế do hệ thống trả về; không coi thao tác mở form hoặc chuyển hướng thanh toán là đặt chỗ thành công.
6. Offer có tiền cọc bằng 0 được xác nhận theo luồng đã duyệt sau khi backend kiểm tra và chấp nhận. Không suy từ tổng giá bằng 0 hoặc dương để quyết định có payment hold.
7. Xem kết quả xác nhận thực tế. Khi quote hết hiệu lực hoặc có xung đột, dùng lỗi/luồng làm mới trên form. Assistant chỉ đọc, chuẩn bị nháp và điều hướng; nháp 15 phút không phải reservation, hold, order hoặc payment.

## Proposed English content

1. Sign in as a Driver, find a suitable facility and select your own car. Search results are advisory and neither hold capacity nor guarantee admission.
2. Select one concrete CAR slot from authoritative registered slot identities and enter the start/end times. Sites and zones support discovery and navigation; they are not zone/capacity booking modes.
3. Review a fresh quote and the form's terms. The immutable offer is referenced by `QuoteId` only, without `QuoteVersion`. A search estimate is not a booking quote.
4. Review the vehicle, slot, interval and deposit before explicitly confirming. The backend decides admission and enforces business checks.
5. The offer's deposit, rather than its total price, determines whether payment holds apply. If a deposit is payable, follow the actual deadline and status returned by the system. Opening the form or following a payment redirect does not prove confirmation.
6. A zero-deposit offer follows the approved confirmation flow after backend validation and acceptance. A zero or positive total price alone does not determine the payment hold.
7. Check the actual confirmation outcome. Use the existing form to handle an expired quote or conflict. The Assistant only reads, prepares and navigates; its 15-minute draft is not a reservation, hold, order or payment.

## Đối chiếu cần owner duyệt

- Operations: named CAR slot, immutable QuoteId-only offer, guarded admission, zero-deposit confirmation and hold lifecycle.
- Payment: deposit/total distinction, deadline and settlement wording.
- Facility: registered slot identities/category and structural eligibility.
- Nguồn: handoff chatbot 01/12/2026 §10; SPARK-273 decision v0.8 và reservation contract amendment 18/11/2026. Đây là đề xuất biên tập để owner duyệt, không thêm business rule.

## Rà soát publication 0.4.1 (chỉ đọc)

Đã tìm toàn bộ các từ “khu vực”, “sức chứa”, “ô ưu tiên”, “zone”, “capacity”, “preferred”, “giá dương”, “price is genuinely zero”. Lỗi booking mode và price/deposit nằm trong `booking-guide` (đoạn Việt khoảng dòng 92–98 và Anh 118–124). Runtime containment loại cả bài khỏi FAQ/provider và trả câu cố định cho nhóm câu hỏi đặt chỗ/hold/deposit.

Các khớp khác thuộc vehicle category, monthly/yearly pass, parking physical observations, walk-in và source links. Chúng không tự quảng bá ba booking mode hoặc lấy tổng giá làm điều kiện hold; không sửa những bài đó trong CP-1. Các câu về alternative allocation/physical location cần owner rà soát tiếp trong revision tổng thể, không dùng để suy ra booking mode hoặc tạo quyền đặt chỗ trong Assistant.
