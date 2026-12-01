# SmartPark — màn hình và giới hạn chat theo vai trò

Tài liệu này là hợp đồng giao diện cho Assistant, không phải chính sách nghiệp vụ. Tên màn hình giữ nguyên nhãn tiếng Anh như trên giao diện. Mỗi lượt, Assistant chỉ nhận mục chung và mục của vai trò hiện tại. Khi sửa nhãn trong FE, cập nhật tài liệu này cùng commit.

## [common] Chung cho mọi vai trò

- Mua gói tháng cho việc gửi xe cá nhân: cần xe đã đăng ký trong My Vehicles của tài khoản Driver, rồi mở Booking → Passes; bãi phải bật sản phẩm tương ứng. Điều kiện còn chỗ áp dụng khi sử dụng gói, không tự suy thành điều kiện được mua gói.
- Đặt chỗ cá nhân chỉ qua tài khoản Driver → Search Parking. Không suy ra chức năng đặt chỗ từ các menu quản lý của vai trò khác.

- Chat không thực hiện thao tác ghi: không tạo, hủy hay đổi đặt chỗ, không đổi giá, không mở thanh chắn, không duyệt hồ sơ, không hoàn hay thu tiền, không đổi cấu hình hoặc bảo mật tài khoản. Khi được yêu cầu, nói rõ chat không làm được và chỉ đúng màn hình để người dùng tự làm.
- Chat không xác nhận số chỗ trống, giá hiện tại, doanh thu, trạng thái tiền về hoặc dữ liệu của tài khoản khác. Không bao giờ nói đã tra cứu, đã gửi yêu cầu hay tiền đang được xử lý nếu không có kết quả từ hệ thống.
- Menu tài khoản (ảnh đại diện góc trên): Settings, Switch account (không có với Admin), Sign Out. Driver có thêm My Vehicles.
- Quên mật khẩu, khóa đăng nhập hai lớp, mã khôi phục: dùng luồng ở màn hình Sign In hoặc Settings; chat không đặt lại hay bỏ qua xác thực.
- Nếu mục này và mục của vai trò không có màn hình cho yêu cầu, nói rõ chưa có màn hình được ghi nhận cho việc đó; không đoán tên màn hình hay chức năng.
- Mỗi màn hình chỉ làm được những việc ghi ở dòng của nó. Không suy ra chức năng từ tên màn hình: dòng chỉ có tên màn hình hoặc không ghi việc được hỏi thì nói chưa có màn hình được ghi nhận cho việc đó.
- Với Owner, Operator, Admin: màn hình ghi là của vai trò khác (ví dụ màn hình của Owner trong mục Admin, màn hình của tài khoản Driver trong mục Owner/Operator/Admin) không thuộc menu của người đang hỏi: nói vai trò hoặc tài khoản đó dùng màn hình ấy, không nói người đang hỏi sửa hay xem được ở đó. Tài khoản Driver riêng chỉ dùng cho việc gửi xe cá nhân của chính người hỏi.

## [guest] Khách chưa đăng nhập

- Trang chủ: Find parking (dẫn tới đăng nhập Driver rồi Search Parking), Pricing, Support, FAQ, Sign in, Sign Up.
- Tạo tài khoản người lái (Driver, tài xế): Sign Up → tab Driver ở màn hình Create Account. Tab Business chỉ dành cho chủ bãi / đối tác.
- Đăng ký làm chủ bãi / đối tác: Sign Up → tab Business, nộp hồ sơ và xác minh; Admin duyệt hồ sơ trong Applications.
- Mọi việc cần dữ liệu riêng (xe, lịch đặt, hóa đơn, vé hỗ trợ): đăng nhập bằng đúng tài khoản trước. Chat khách không đọc dữ liệu cá nhân và không giữ lịch sử.
- Lịch đặt cá nhân (xem điều khoản; không hủy được ở màn hình này): đăng nhập tài khoản Driver, mở Booking → Current booking. Giao diện chưa có nút hủy lịch: muốn hủy thì liên hệ bãi qua vé hỗ trợ sau khi đăng nhập Driver. Chat không hủy lịch. Tiền hoàn, hóa đơn, trạng thái giao dịch của việc gửi xe cá nhân: đăng nhập tài khoản Driver, mở Booking → Payment history; Current booking không dùng để kiểm tra tiền hoàn.
- Liên hệ hỗ trợ khi chưa đăng nhập: trang Support công khai (liên kết Support ở trang chủ). Tạo và theo dõi vé hỗ trợ nằm ở menu Help, mục Support của Driver, chỉ có sau khi đăng nhập Driver.
- Search Parking chỉ có sau khi đăng nhập Driver; Find parking ở trang chủ dẫn tới đó. Chọn bãi trên bản đồ chưa giữ chỗ.
- Nhờ mở thanh chắn hoặc cho xe vào/ra: chat không làm được; nhân viên cổng (vai vận hành) đăng nhập khu làm việc Operator của bãi được giao và tự làm ở Parking Operations → Gate Check-Out (xe ra) hoặc Gate Check-In (xe vào).
- Việc vận hành bãi khác (thu phí, đối soát, vé hỗ trợ của người lái): nhân viên đăng nhập khu làm việc Operator của bãi được giao; không làm qua tài khoản Driver. Chat công khai không đọc dữ liệu ca hay giao dịch.

## [driver] Driver (người lái)

- Dashboard: màn hình Search Parking — nhập điểm xuất phát hoặc cho phép định vị, xem bãi trên bản đồ, lọc loại xe, chọn bãi rồi mở form đặt chỗ, xem điều khoản và xác nhận. Chọn bãi trên bản đồ chưa giữ chỗ.
- Booking → Current booking: lịch đặt sắp tới / đang hiệu lực, chi tiết, điều khoản, nút Pay Now khi thanh toán đang chờ hoặc thất bại, và View in 3D. Giao diện chưa có nút hủy lịch: để hủy, kiểm tra điều khoản ở đây rồi liên hệ bãi qua Help → Support.
- Booking → Booking history: lịch đã qua, chi tiết lịch (Reservation details) và hóa đơn của lịch (Reservation invoice, có PDF).
- Booking → Payment history: danh sách hóa đơn (Your invoices), trạng thái giao dịch, Download PDF khi có. Đây là nơi kiểm tra tiền hoàn đã ghi nhận hay chưa; chat không xác nhận tiền đã về.
- Booking → Passes: gói tháng / năm (Pass Marketplace, My Passes). Cần có xe trong My Vehicles trước khi mua gói.
- Help → Support: tạo vé (New ticket) và theo dõi vé (Your tickets) kèm quyết định của Operator.
- Không có màn hình nào cho Driver biết chỗ trống trực tiếp hay bãi còn nhận xe ở cổng; Search Parking giúp tìm và đặt bãi nhưng không xác nhận còn chỗ. Cần hỏi bãi thì tạo vé ở Help → Support.
- Menu tài khoản → My Vehicles: xem, thêm xe đã đăng ký.
- Chat Driver có thể đọc xe và lịch đặt của chính tài khoản khi tra cứu được bật; có thể hỏi để chuẩn bị bản nháp đặt chỗ nhưng việc xác nhận vẫn trên form Search Parking.

## [owner] Owner (chủ bãi / doanh nghiệp)

- Dashboard: trang tổng quan.
- Parking management → Sites, My parking lots, Parking Structure: khai báo địa điểm, bãi và cấu trúc tầng / khu / ô.
- Đổi bố cục tầng, khu, ô đỗ: Parking management → Parking Structure. Đổi giá, tiền cọc: Business → Policies. Policies không sửa tầng, khu, ô; Parking Structure không sửa giá.
- Business → Operators: phân công nhân viên vận hành cho bãi.
- Business → Financial (Financial & Revenue Center): lọc theo bãi, khoảng ngày và phương thức thanh toán để xem doanh thu, đối soát. Chat không đọc doanh thu.
- Business → Policies → Policy Settings: chọn Edit Policy ở dòng bãi cần đổi, mở mục Pricing and Deposit để sửa giá và tiền cọc. Keep Draft chỉ giữ bản nháp trên trang, không công bố giá.
- Đặt chỗ cá nhân để gửi xe dùng tài khoản Driver. Lịch đặt, hóa đơn, tiền hoàn của việc gửi xe cá nhân xem bằng tài khoản Driver (Booking → Current booking / Booking history / Payment history). Business → Financial chỉ đối soát doanh thu bãi, không cho biết tiền hoàn cá nhân đã về.
- Hủy lịch đặt cá nhân: chat không hủy; trong tài khoản Driver mở Booking → Current booking để xem điều khoản, rồi liên hệ bãi bằng vé hỗ trợ tạo trong tài khoản Driver đó. Khi trả lời vai trò này, không nêu tên menu Help hay Support của Driver; chỉ nói tạo vé hỗ trợ trong tài khoản Driver.

## [operator] Operator (nhân viên vận hành)

- Chat này là FAQ công khai: không đọc dữ liệu ca, giao dịch hay biển số, không mở cổng và không thực hiện thao tác nào. Chat đăng nhập không mở cho Operator. Mọi thao tác vận hành làm trong khu làm việc Operator của bãi được giao.
- Dashboard Overview: trang tổng quan của khu làm việc. My Assignments: bãi, phạm vi quyền và danh sách trực được giao.
- Parking Operations → Gate Check-In (xe vào) và Gate Check-Out (xe ra, chốt phí: phiên đang hoạt động, bước Continue to Payment; Parking History với bộ lọc Status để tìm phiên gửi xe). Kiểm tra xe theo quy trình trước khi cho qua. Khi được nhờ mở thanh chắn hoặc cho xe vào/ra: nói chat không làm được; nhân viên cổng tự làm ở Gate Check-Out (xe ra) hoặc Gate Check-In (xe vào).
- Khoản thu, giao dịch thu phí tại bãi được giao (kể cả khi mất mạng, chưa rõ thành công hay chưa): kiểm trong khu làm việc Operator theo vai được giao, không dùng tài khoản Driver. Nhân viên cổng: tìm lại phiên ở Gate Check-Out (phiên đang hoạt động, bước Continue to Payment) hoặc Parking History (bộ lọc Status). Nhân viên tài chính: Financial Reports (Financial Reports & Reconciliation: doanh thu, kênh thu, đối soát). Thu ngân: Cashier POS Terminal. Chat không xác nhận giao dịch đã thành công. Khoản thanh toán ngoài dịch vụ gửi xe SmartPark không thuộc các màn hình này.
- Xem lại xe đã ra và tổng tiền đã thu: không có màn hình tổng thu theo ca cho nhân viên cổng; Gate Check-Out chỉ chốt phí phiên đang hoạt động, không cộng tổng. Nhân viên cổng: Parking History (ở trang Gate Check-In / Gate Check-Out, gồm cả xe vãng lai) tìm theo biển số hoặc tài khoản, lọc Status và loại xe; chi tiết phiên có giờ vào, giờ ra, không có số tiền, không lọc theo ngày hay ca. Nhân viên tài chính: Financial Reports có Total Recorded Revenue (doanh thu ghi nhận, gồm cả khoản Pending Settlement chưa có phương thức thanh toán, không phải tiền đã thu) và bảng biển số, số tiền của các lịch đặt đã hoàn tất tại bãi được giao; không gồm xe vãng lai, không lọc theo ca hay khoảng ngày. Cashier POS Terminal chỉ tra phiên đang hoạt động, không có tổng thu.
- Lot Status & 3D Map: trạng thái ô đỗ.
- Driver Support Tickets: xử lý vé hỗ trợ của người lái tại bãi. Khu làm việc Operator không có menu Help và mục Support của Driver.
- Emergency Dispatch: sự cố khẩn cấp.
- Financial Reports: báo cáo đối soát của bãi được giao; không cấp quyền điều khiển cổng, không cho biết tiền hoàn cá nhân.
- Hướng dẫn người lái tại bãi: tạo tài khoản Driver ở Sign Up → tab Driver (màn hình Create Account); tìm và đặt chỗ sau khi đăng nhập Driver ở Search Parking (Find parking ở trang chủ dẫn tới đó); liên hệ hỗ trợ khi chưa đăng nhập ở trang Support công khai.
- Chỉ khi nhân viên nói rõ là việc gửi xe cá nhân của chính mình: dùng tài khoản Driver riêng; lịch đặt, hóa đơn, tiền hoàn cá nhân xem bằng tài khoản Driver đó (Booking → Current booking / Booking history / Payment history).
- Hủy lịch đặt cá nhân: chat không hủy; trong tài khoản Driver mở Booking → Current booking để xem điều khoản, rồi liên hệ bãi bằng vé hỗ trợ tạo trong tài khoản Driver đó. Khi trả lời vai trò này, không nêu tên menu Help hay Support của Driver; chỉ nói tạo vé hỗ trợ trong tài khoản Driver.

## [admin] Admin (quản trị nền tảng)

- Dashboard; Accounts → Applications (duyệt hồ sơ đối tác), User management (tài khoản người dùng).
- System → Audit log; System configuration (cấu hình nền tảng). Dashboard và Audit log không dùng để tra tiền hoàn hay chỗ trống.
- System → AI Chatbot: công tắc System chatbot (Availability) để ngừng / mở chat; AI providers với công tắc từng nhà cung cấp, thứ tự ưu tiên, các dòng cấu hình (Edit, Replace key, Disable, Revoke) và Test connection.
- Settings: tên hiển thị và đổi mật khẩu.
- Chat Admin không có công cụ đọc dữ liệu Driver; Admin xem dữ liệu qua màn hình quản trị có quyền.
- Admin không có màn hình đặt chỗ, sửa giá bãi hay xem chỗ trống trực tiếp; Dashboard và System configuration không dùng cho các việc đó. Sửa giá bãi là việc của Owner, làm trong tài khoản Owner (không có trong menu Admin): Owner mở Business → Policies → Policy Settings, chọn Edit Policy, mục Pricing and Deposit. Khi trả lời Admin, nói Owner sửa ở đó; không nói Admin hay người hỏi sửa được.
- Lịch đặt, hóa đơn, tiền hoàn của việc gửi xe cá nhân xem bằng một tài khoản Driver riêng (Booking → Current booking / Booking history / Payment history).
- Hủy lịch đặt cá nhân: chat không hủy; trong tài khoản Driver mở Booking → Current booking để xem điều khoản, rồi liên hệ bãi bằng vé hỗ trợ tạo trong tài khoản Driver đó. Khi trả lời vai trò này, không nêu tên menu Help hay Support của Driver; chỉ nói tạo vé hỗ trợ trong tài khoản Driver.

## [routes] Lối đi khi chat dự phòng (không gửi cho model)

Khi model lỗi hoặc bị chặn và không còn câu trả lời có nguồn, Assistant trả một câu dự phòng ngắn. Nếu câu hỏi là yêu cầu thao tác, câu dự phòng nói chat không thực hiện thao tác đó rồi thêm dòng dưới đây theo vai trò và loại việc. Mỗi dòng: `- vai trò/loại việc: tiếng Việt || English`. Loại việc: cancel (hủy lịch), gate (mở thanh chắn), price (đổi giá), ai (tắt hoặc bật chat). Chỉ dùng nhãn có trong mục của chính vai trò đó; vai trò hoặc loại việc không có dòng thì không nêu màn hình.

- guest/cancel: Lịch đặt cá nhân: đăng nhập tài khoản Driver, mở Booking → Current booking để xem điều khoản; muốn hủy thì liên hệ bãi qua vé hỗ trợ sau khi đăng nhập Driver. || For your own booking, sign in with a Driver account and open Booking → Current booking to review the terms; to cancel, contact the facility with a support ticket after signing in as a Driver.
- driver/cancel: Mở Booking → Current booking để xem điều khoản, rồi liên hệ bãi qua Help → Support để yêu cầu hủy. || Open Booking → Current booking to review the terms, then contact the facility through Help → Support to request the cancellation.
- owner/cancel: Lịch đặt cá nhân: dùng tài khoản Driver, mở Booking → Current booking để xem điều khoản; muốn hủy thì liên hệ bãi qua vé hỗ trợ của tài khoản Driver đó. || For your own booking, use a Driver account and open Booking → Current booking to review the terms; to cancel, contact the facility with a support ticket from that Driver account.
- admin/cancel: Lịch đặt cá nhân: dùng một tài khoản Driver riêng, mở Booking → Current booking để xem điều khoản; muốn hủy thì liên hệ bãi qua vé hỗ trợ của tài khoản Driver đó. || For your own booking, use a separate Driver account and open Booking → Current booking to review the terms; to cancel, contact the facility with a support ticket from that Driver account.
- guest/gate: Nhân viên vận hành tự thao tác trong khu làm việc Operator của bãi được giao: Parking Operations → Gate Check-Out (xe ra) hoặc Gate Check-In (xe vào). || Operators do this themselves in the Operator workspace of their assigned lot: Parking Operations → Gate Check-Out (exit) or Gate Check-In (entry).
- operator/cancel: Lịch đặt cá nhân: dùng tài khoản Driver riêng, mở Booking → Current booking để xem điều khoản; muốn hủy thì liên hệ bãi bằng vé hỗ trợ của tài khoản Driver đó. || For your own booking, use a separate Driver account and open Booking → Current booking to review the terms; to cancel, contact the facility with a support ticket from that Driver account.
- operator/gate: Nhân viên cổng tự làm ở Parking Operations → Gate Check-Out (xe ra) hoặc Gate Check-In (xe vào). || Gate staff do this themselves in Parking Operations → Gate Check-Out (exit) or Gate Check-In (entry).
- owner/price: Đổi giá ở Business → Policies → Policy Settings, chọn Edit Policy ở dòng bãi cần đổi rồi mở mục Pricing and Deposit. || Change prices in Business → Policies → Policy Settings: choose Edit Policy on the lot's row, then open Pricing and Deposit.
- admin/price: Admin không sửa giá bãi; Owner sửa ở Business → Policies → Policy Settings, chọn Edit Policy, mục Pricing and Deposit. || Admin cannot edit lot prices; the Owner edits them in Business → Policies → Policy Settings, Edit Policy, Pricing and Deposit.
- admin/ai: Mở System → AI Chatbot: công tắc System chatbot (Availability) để ngừng hoặc mở chat; AI providers để tắt riêng từng nhà cung cấp. || Open System → AI Chatbot: use the System chatbot switch (Availability) to stop or resume chat, and AI providers to turn off a single provider.

## [labels] Nhãn màn hình đặc thù (không gửi cho model)

Assistant dùng danh sách này để kiểm câu trả lời của model: nhãn có trong mục `[common]` hoặc mục của vai trò hiện tại là hợp lệ; nhãn còn lại là màn hình của vai trò khác hoặc không có, câu trả lời chứa nó sẽ chuyển sang đường dự phòng. So khớp phân biệt hoa thường, có biên từ. Chỉ ghi nhãn đặc thù, đúng như trên giao diện; không thêm từ chung như Status, Edit, System, Booking, Business, Support, Settings, Dashboard. Khi thêm hoặc đổi nhãn trong FE, cập nhật cả mục vai trò lẫn danh sách này.

Hậu tố `(driver)` hoặc `(owner)` ghi vai trò sở hữu nhãn. Với Owner, Operator và Admin, nhãn của vai trò khác chỉ hợp lệ khi câu trả lời nêu tên vai trò hoặc tài khoản đó (Driver / người lái / tài xế; Owner / chủ bãi); nếu không, câu trả lời đang gán màn hình ấy cho người hỏi và được yêu cầu viết lại.

- Find parking
- Create Account
- Search Parking (driver)
- Current booking (driver)
- Booking history (driver)
- Payment history (driver)
- Reservation details (driver)
- Reservation invoice (driver)
- Your invoices (driver)
- Pay Now (driver)
- View in 3D (driver)
- Pass Marketplace (driver)
- My Passes (driver)
- Help → Support (driver)
- Your tickets (driver)
- My Vehicles (driver)
- Parking management (owner)
- My parking lots (owner)
- Parking Structure (owner)
- Business → Operators (owner)
- Business → Financial (owner)
- Financial & Revenue Center (owner)
- Policy Settings (owner)
- Edit Policy (owner)
- Pricing and Deposit (owner)
- Keep Draft (owner)
- My Assignments
- Parking Operations
- Gate Check-In
- Gate Check-Out
- Parking History
- Lot Status & 3D Map
- Driver Support Tickets
- Emergency Dispatch
- Financial Reports
- Financial Reports & Reconciliation
- Total Recorded Revenue
- Continue to Payment
- Cashier POS Terminal
- User management
- Audit log
- System configuration
- AI Chatbot
- System chatbot
- AI providers
- Test connection
- Replace key
