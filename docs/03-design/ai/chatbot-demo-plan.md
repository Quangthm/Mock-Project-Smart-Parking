# AI Chatbot — Kế hoạch triển khai tới demo 04/12/2026

**Ngày:** 01/12/2026 · **Nhánh:** `cleanup-ai-chatbot` @ `e44aa655` (đã merge `develop` `27053eab` có SPARK-272, đã push) · **Theo:** handoff SPARK-272 v1.1 (D01–D13)

Em cần hoàn thành hành trình **hỏi đáp → tìm bãi → chọn bãi → mở form đặt chỗ** trước buổi demo thứ 6. Tài liệu này gồm phạm vi demo, lịch làm, những việc cần anh duyệt (mục 2) và ảnh hưởng tới thành viên khác. Mọi phần đều giữ D01: chatbot chỉ đọc và chuẩn bị, không tạo hay sửa nghiệp vụ.

## 1. Hiện trạng sau merge (01/12)

- Merge `develop` vào nhánh chatbot: **0 conflict**, merge commit `4bbe87c5`. Không file Assistant hay FE chat nào bị `develop` sửa.
- Contract `/api/parking-search` trên `develop` khớp DTO mà Assistant đang đọc; 62 test tìm bãi của Assistant PASS.
- Sửa lỗi đọc bảng mức hoàn khi file có xuống dòng CRLF (`19995115`). Test IoT: **1679 PASS / 0 FAIL / 7 SKIP**.
- Test có sẵn, không do chatbot: 3 test FE `operator-provisioning.test.cjs` (phần FE Owner dashboard).
- Bốn điểm Assistant chưa dùng: `keyword`/`sort`, mã lỗi cursor 409/400, Guest search, `last-booked-location`.

## 2. Cần anh duyệt (xin trả lời trong hôm nay)

| # | Nội dung | Em đề xuất | Anh chọn |
|---|---|---|---|
| Q1 | **D13 privacy:** cho bắt đầu code theo file/test plan ở mục 4.1 | Duyệt sớm (handoff cho phép) | ☐ Đồng ý ☐ Sửa |
| Q2 | **Thêm trường vị trí tùy chọn** vào API chat của Assistant (mục 4.2). Chỉ thêm trường, không phá contract cũ | Cần để gửi tọa độ GPS không qua nội dung tin nhắn (D07/D13) | ☐ Đồng ý ☐ Sửa |
| Q3 | **Checkpoint B** (tìm bãi) theo plan ở mục 4.3, bắt đầu sau Q1 | Làm song song với D13; chỉ bật khi D13 đạt | ☐ Đồng ý ☐ Sửa |
| Q4 | **Checkpoint C:** nhờ anh điều phối FE booking owner làm entry point "mở booking theo `siteId` + prefill" (D12), cần trước **thứ 5** | Nếu không kịp, demo dùng **bản dự phòng C-lite** (mục 4.4) | ☐ FE owner làm ☐ Dùng C-lite cho demo |
| Q5 | **Demo dùng cấu hình local** `Assistant__Faq__Pipeline=llm` và bật read flags. Không đổi mặc định compose (D09/D10) | Chỉ là cấu hình demo, không release | ☐ Đồng ý |

## 3. Phạm vi demo

| Mức | Nội dung |
|---|---|
| **Bắt buộc** | FAQ hiện có; D13 privacy; tìm bãi bằng câu tự nhiên (tên bãi, loại xe, bán kính, rẻ nhất/nhiều chỗ nhất, khung giờ, chỉ bãi còn chỗ) với vị trí GPS; thẻ bãi có nút **"Chọn bãi"**; chọn bãi → mở form đặt chỗ (C hoặc C-lite) |
| **Nếu kịp** | Guest tìm bãi; vị trí bãi đặt gần nhất cho Driver; trang tiếp theo có xử lý `SEARCH_CHANGED` / `CURSOR_EXPIRED` |
| **Sau demo** | Tra cứu phiên đỗ/hóa đơn/thanh toán (E, D04); holdout và đổi mặc định LLM (D09); gỡ legacy (D10); publish knowledge mới (C01, chờ owner duyệt nội dung) |

## 4. Kế hoạch chi tiết

### 4.1. D13 — Privacy (P0, prerequisite của B)

| Việc | File (đều thuộc Assistant) |
|---|---|
| Loại khỏi history gửi provider các lượt là tra cứu cá nhân hoặc tìm bãi; nhận biết bằng dữ liệu đã lưu của câu trả lời (mode, outcome, thẻ), không đoán bằng regex | `Knowledge/KnowledgeChatPipeline.cs` (`History`) |
| Lọc câu hỏi hiện tại trước khi gửi provider: UUID, tọa độ, biển số VN, cùng các secret đã có. Không lọc an toàn được thì trả lời hỏi lại, không gọi provider | `Guest/KnowledgeChatGuard.cs` + một type sanitizer riêng (một type mỗi file) |
| Áp dụng cho lần gọi đầu, lần viết lại (repair) và fallback | `KnowledgeChatPipeline.cs`, `ChatHandlers.cs` |
| Không đưa vị trí, query tìm bãi hay thẻ dữ liệu vào prompt hoặc log | `FaqRequestTrace.cs` (kiểm lại) |

**Test** (mock transport bắt payload thật gửi provider, chỉ dùng dữ liệu giả): P06 (`reservation details <UUID>` rồi hỏi FAQ; tìm bãi rồi hỏi FAQ), P07 (biển số / UUID / tọa độ trong câu FAQ, cả lần viết lại), P08 (đổi tài khoản, token hết hạn, provider lỗi), cùng P01–P03 hiện có. Chạy toàn bộ `SmartParking.IoTService.Tests`.

### 4.2. Đề xuất thêm trường vị trí vào API chat (Q2)

- `POST /api/assistant/conversations/{id}/messages` và `POST /api/assistant/guest/messages` nhận thêm trường **tùy chọn** `origin: { latitude, longitude, source: "gps" | "history" | "manual" }`. Client cũ không gửi trường này vẫn chạy như trước.
- Backend kiểm tra phạm vi tọa độ. Trường này **chỉ dùng cho lời gọi tìm bãi**: không ghi vào nội dung tin nhắn, không gửi provider, không ghi log.
- Cập nhật S01 §3, §5 theo thay đổi này.

### 4.3. Checkpoint B — Tìm bãi (P1)

**Backend Assistant (không đụng service khác, chỉ gọi API Operations đã có):**

| Việc | File |
|---|---|
| Parser ý định có cấu trúc: loại xe, bán kính, `keyword`, `sort`, `availableOnly`, khoảng giờ, giá. Có validation cố định; hỏi lại khi thiếu loại xe, hoặc khi chỉ có một mốc giờ tương lai (S11) | `Chat/ParkingSearch.cs` (tách parser thành type riêng) |
| Gửi `keyword`/`sort`; bỏ kiểm "bắt buộc xếp theo khoảng cách" nhưng giữ thứ tự server; giữ các kiểm tra phòng thủ khác. Chỉ nới freshness khi có fixture hợp lệ bị từ chối (§5.5) | `Infrastructure/Assistant/ParkingSearchClient.cs` |
| Phân biệt `409 SEARCH_CHANGED`, `409 CURSOR_EXPIRED`, `400 INVALID_CURSOR`; khi gặp thì bắt đầu lại từ trang 1, không nối trang cũ | `OwnerReadClient.cs`, `OwnerReadFailure` |
| Trang tiếp theo dùng query đã lưu (origin, filter, cursor), không parse lại câu cũ, không xin lại GPS | `Chat/SearchReadTool.cs` |
| Vị trí bãi đặt gần nhất cho Driver (`GET /api/me/discovery/last-booked-location`), phân biệt `data:null` với 401/403/503. Nếu kịp | `OwnerReadClient.cs` + contract mới |
| Guest tìm bãi: đường riêng, không qua `ReadTools.Require()` của dữ liệu cá nhân. Nếu kịp | `Guest/GuestHandlers.cs` + type mới |

**FE chat:**
- `DriverChatbot.tsx`: nút "Dùng vị trí hiện tại" (xử lý từ chối, không hỗ trợ, hết giờ); vị trí chọn tay ưu tiên hơn GPS về muộn (S04); thẻ bãi thêm nút "Chọn bãi" và câu chữ trạng thái theo §5.4.
- `FloatingChatbot.tsx` (Guest, nếu kịp): thêm hiển thị thẻ bãi.

**Test:** S01–S21 bằng fixture, sau đó smoke trên stack thật.

### 4.4. Checkpoint C — Chọn bãi → mở form

**Phía chatbot:** tái dùng `assistantBookingPreview.ts`. Bãi lấy từ nút "Chọn bãi" (`siteId` thật); xe chọn từ thẻ `/api/vehicles` (`vehicleId` thật, không dùng biển số). Nháp lưu ở client, sống 15 phút (D03), gắn với tài khoản và xóa khi đổi tài khoản. Có thẻ review với nút "Mở form đặt chỗ". Guest bấm thì phải đăng nhập, xem lại nháp, và không tự gửi.

**Bản đầy đủ (cần FE booking owner, D12):** entry point nhận `siteId` + prefill tùy chọn, tự tải `ParkingLot` từ nguồn được duyệt, rồi mở `BookingFlow` hiện có. Việc chọn slot, quote, admission và thanh toán giữ nguyên. Em chỉ gọi entry point, không sửa `BookingFlow`.

**Bản dự phòng C-lite (không sửa code FE booking):** nút "Mở form" phát sự kiện `sp:dashboard-nav` có sẵn để mở màn **Tìm bãi** (widget đã dùng sự kiện này), đồng thời hiện tên bãi và khung giờ đã chọn để người dùng chọn lại. Không có prefill thật; em sẽ ghi rõ đây là bản tạm cho demo.

**Lưu ý cho FE owner:** `FindParking` hiện dùng `/api/discovery` cũ và `mapDiscoveryLot` dựng slot từ `availableCount`. Chatbot không tái dùng cách này (AV-01); hướng xử lý do FE owner và anh quyết.

**Test:** B01–B07, trong đó B05 là đặt chỗ thường không qua chat không bị ảnh hưởng.

### 4.5. C01 — Knowledge (song song, không chặn demo)

Em soạn bản publication mới sửa bài đặt chỗ: một ô ô tô cụ thể, quote chỉ dùng `QuoteId`, tiền cọc quyết định giữ chỗ chờ thanh toán, bỏ lời hứa đặt theo khu vực / theo sức chứa. Bản này đi đúng quy trình manifest + hash và chờ Operations/Payment/Facility duyệt nội dung, không tự publish. **Khi demo sẽ tránh câu hỏi FAQ về chế độ đặt, giữ chỗ và tiền cọc** cho tới khi bản mới được duyệt.

## 5. Lịch làm

| Ngày | Việc |
|---|---|
| **Thứ 3 (01/12)** | Gửi kế hoạch này; nhận duyệt Q1–Q5; trao đổi FE booking owner; smoke tìm bãi trên stack hiện tại |
| **Thứ 4 (02/12)** | D13 + test payload; B backend (parser, adapter, cursor, trường vị trí) |
| **Thứ 5 (03/12)** | B FE (GPS, thẻ bãi, nút Chọn bãi); C phía chatbot (nháp 15 phút, review, mở form). Nếu kịp: Guest search, vị trí lịch sử |
| **Thứ 6 (04/12) sáng** | Chạy toàn hành trình trên stack thật; chuẩn bị kịch bản demo; kiểm cấu hình và key provider |

Mỗi phần commit riêng, kèm kết quả test thật và kiểm tra một named type mỗi file. Em không tự merge vào `develop`; anh review trước khi merge.

## 6. Ảnh hưởng tới thành viên khác (theo service owner)

| Việc | Sửa ở đâu | Cần ai | Mức |
|---|---|---|---|
| D13, B backend | Assistant (IoTService) | Không | Không ảnh hưởng |
| Trường vị trí API chat | Assistant API + `assistantApi.ts` | Anh duyệt (Q2) | Cần duyệt |
| Thẻ bãi, GPS trên widget Driver | `DriverChatbot.tsx` | Không | Không ảnh hưởng |
| Guest hiển thị thẻ bãi | `FloatingChatbot.tsx` (dùng chung) | FE owner xem diff | Thấp |
| Vị trí bãi đặt gần nhất | Assistant + bật `Assistant__Reads__Operations__Enabled` | Không (cấu hình) | Không ảnh hưởng |
| C bản đầy đủ | `BookingFlow` / `DriverDashboard` (entry point) | **FE booking owner (D12)** | Phụ thuộc |
| C-lite | Chỉ widget chat | Không | Không ảnh hưởng |
| C01 knowledge | Chỉ bản nháp | Operations/Payment/Facility duyệt nội dung | Không chặn demo |
| Dữ liệu demo | Seed/môi trường | Người chạy stack: bãi CAR đã publish, có tọa độ, giá, chỗ | Cần chuẩn bị |

## 7. Rủi ro và cách xử lý

| Rủi ro | Cách xử lý |
|---|---|
| Duyệt chậm | Gom thành 5 câu yes/no (mục 2); D13 và B backend chỉ nằm trong Assistant |
| FE owner không kịp entry point | Dùng C-lite cho demo, làm bản đầy đủ sau |
| Stack demo: HTTPS origin, dữ liệu bãi, giá | Smoke ngay thứ 3; báo sớm nếu thiếu dữ liệu publish |
| Hết quota provider | Hai key thuộc hai project khác nhau. Khi provider lỗi, FAQ trả "đang bận", còn tìm bãi vẫn chạy vì không đi qua AI |
| FAQ đặt chỗ nói sai (C01) | Tránh nhóm câu này khi demo cho tới khi knowledge mới được duyệt |

Sau demo em gửi bản Checkpoint A đầy đủ (ma trận API/ý định/vai trò, test plan chi tiết, trace `OwnReservationHosting`) và cập nhật S01/S06/roadmap theo handoff.
