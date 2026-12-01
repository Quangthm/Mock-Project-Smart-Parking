# Phản hồi handoff SPARK-272 AI Chatbot — Checkpoint A (bản đầu)

**Ngày:** 29/11/2026 · **Phản hồi cho:** `SPARK-272-AI-Chatbot-Architecture-Handoff.md` · **Nhánh:** `cleanup-ai-chatbot` @ `b3cb6bb2`

Em đã đọc handoff và đối chiếu với source. Em đồng ý D01–D06 và thứ tự A → E. Tài liệu này gửi trước các điểm phát hiện khi đối chiếu code, gồm **2 việc cần anh chốt** và **3 rủi ro** ảnh hưởng tới Checkpoint B/C/D. Phần còn lại của Checkpoint A (file plan, test plan, D04) em gửi ở bản sau.

**Mức kiểm chứng:** chỉ đọc source và lịch sử git. Chưa chạy test, chưa chạy stack hay provider thật. Không sửa code, không stage/commit/push.

## 1. Cần anh chốt

### 1.1. Checkpoint B phụ thuộc SPARK-272 — đã giải quyết (01/12/2026)

**Hiện trạng sau merge:**
- SPARK-272 đã vào `develop` qua PR #122 (`origin/develop` = `27053eab`). Commit AV-E1a `e2cc2e51` và tip nhánh SPARK-272 `a69d59d1` đều là ancestor của `origin/develop`.
- Đã merge `origin/develop` vào `cleanup-ai-chatbot` theo D11 (chỉ qua `develop`, không merge/cherry-pick nhánh feature): merge commit `4bbe87c5`, parent `c7b74120` (nhánh chatbot) và `27053eab` (develop). Merge không có conflict. Trước merge: nhánh chatbot hơn 12 / thiếu 34 commit so với `origin/develop` (merge-base `c1343a48`); sau merge nhánh chatbot không còn thiếu commit nào của `origin/develop`.
- Trên nhánh chatbot, `GET /api/parking-search` đã có `keyword` và `sort` (mặc định `distance`), và đã có `GET /api/me/discovery/last-booked-location` (role driver).
- Response `/api/parking-search` khớp DTO Assistant đang deserialize (`ParkingSummary`/`ParkingSearchPage`); 62 test search của Assistant PASS.

**Việc còn lại cho Checkpoint B** (chỉ trong code chatbot, chưa làm): gửi `keyword`/`sort` và nới bước kiểm thứ tự khoảng cách trong adapter khi `sort` ≠ `distance`; phân biệt `SEARCH_CHANGED`/`CURSOR_EXPIRED` (409) và `INVALID_CURSOR` (400); Guest search qua endpoint ẩn danh; dùng `last-booked-location` cho D02a.

### 1.2. Checkpoint C cần FE booking cung cấp cách mở `BookingFlow` từ `siteId`

**Hiện trạng:**
- `BookingFlow` nhận một đối tượng `ParkingLot` đầy đủ (prop `lot`). `DriverDashboard` lấy đối tượng này khi người dùng bấm đặt trong `FindParking`.
- `FindParking` lấy dữ liệu từ `driverDiscoveryApi` (`/api/discovery`), không phải từ `/api/parking-search` mà chatbot dùng.
- Từ kết quả tìm bãi, chatbot chỉ có `siteId` và các trường công khai, nên không dựng được `ParkingLot` mà không đụng code FE booking.

**Lý do cần chốt:** đây là điểm nối chính của Checkpoint C mà handoff mục 6.4 chưa nêu. Nếu chatbot tự dựng `ParkingLot` thì sẽ tạo một nguồn dữ liệu bãi thứ hai, trái mục 3 của handoff.

**Đề xuất:** FE booking owner cung cấp entry point kiểu "mở booking theo `siteId` + prefill tùy chọn": tự tải `ParkingLot` bằng nguồn FE đang dùng, giữ nguyên luồng chọn slot, quote và thanh toán. Em sẽ gửi file plan cụ thể để owner duyệt, như mục 6.4 yêu cầu.

## 2. Rủi ro phát hiện khi đối chiếu code

### 2.1. Privacy: câu hỏi cũ được gửi nguyên văn lên provider (P02/P03 hiện sẽ FAIL)

**Kết quả trace** (`KnowledgeChatPipeline.History`):

| Dữ liệu | Có gửi provider không |
|---|---|
| Thẻ dữ liệu (xe, lịch đặt, bãi) | Không gửi. Chỉ phần `Content` chung chung được đưa vào history |
| Câu hỏi của người dùng trong 6 lượt gần nhất | **Gửi nguyên văn** |
| Câu chứa OTP, mật khẩu, thẻ, CCCD, số điện thoại | Bị loại khỏi history (`ContainsSensitive`) |
| Câu chứa UUID lịch đặt, tọa độ, biển số | **Không bị loại** |
| Log FAQ (`FaqRequestTrace`) | Không chứa nội dung câu hỏi hay câu trả lời |

**Ví dụ cụ thể:**
- Nút "Xem chi tiết" trên thẻ lịch đặt gửi câu `reservation details <UUID>`.
- Câu tìm bãi hiện chứa tọa độ chính xác.
- Cả hai được lưu thành câu hỏi, rồi được gửi sang Gemini/OpenAI ở lượt FAQ kế tiếp.

**Lý do báo:** handoff mục 8.1 đã nghi ngờ rủi ro này, và trace xác nhận là có thật. Khi thêm GPS và vị trí lịch sử ở Checkpoint B, rủi ro còn tăng (tọa độ thật của người dùng).

**Đề xuất:** đưa vào Checkpoint D, làm trước hoặc song song với B, trong phạm vi Assistant:
- Không đưa vào history các lượt là tra cứu dữ liệu cá nhân hoặc tìm bãi.
- Tọa độ GPS gửi qua trường có cấu trúc, không nằm trong nội dung câu hỏi.
- Bổ sung lọc UUID, tọa độ và biển số trước khi gửi provider.

### 2.2. Adapter tìm bãi phải sửa thêm (chỉ trong code chatbot)

`ParkingSearchClient` hiện chặt hơn contract SPARK-272, nên sẽ báo lỗi ở những trường hợp hợp lệ:
- Bắt buộc kết quả xếp theo khoảng cách. Gặp `sort=price` hoặc `sort=availability` thì cả trang bị coi là `dependency_unavailable`. Handoff `SPARK-272-chatbot-search.md` của Operations cũng ghi điểm này.
- Chỉ một bãi có dữ liệu Facility không còn mới là cả trang bị coi là lỗi. Handoff mục 5.4 lại muốn bãi stale được hiển thị kèm nhãn.
- Chưa xử lý `409 SEARCH_CHANGED` và `CURSOR_EXPIRED` (bắt đầu lại từ trang 1).
- Read tool chỉ cho role `driver`, nên Guest chưa tìm được bãi (D02c).
- Câu tìm bãi phải theo cú pháp tọa độ cố định. Cần parser ý định theo mục 5.3.

**Lý do báo:** phạm vi Checkpoint B lớn hơn việc "thêm tham số". Tất cả nằm trong Assistant nên không cần owner khác sửa. Em chỉ cần Operations xác nhận đúng contract cuối trên nhánh merge.

### 2.3. Docs và contract cũ cần sửa trong Checkpoint A

| Tài liệu | Điểm cần sửa |
|---|---|
| S01 §15–17 | Wire cũ (`POST /api/me/reservations`, `quoteVersion`) khác SPARK-273 thật (`/api/reservation-quotes`, `/api/reservation-requests` + `Idempotency-Key`, chỉ dùng `QuoteId`) |
| S01 §5, §11 và S06 | Vẫn ghi "không GPS, không geocoder". Cập nhật theo D02a/D02c (GPS có permission, fallback lịch sử, Guest search); geocoding vẫn hoãn |
| `chatbot-roadmap.md` | Vẫn ghi đặt chỗ bị chặn chờ G04/G06 (SPARK-273) |
| `chatbot-current-state.md` | Mục 7 ghi người phối hợp theo git: sửa thành theo service owner. Bỏ ý "tìm theo tên cần Facility" |

## 3. Đã xác nhận khớp với handoff

- DTO kết quả tìm bãi mà chatbot đang deserialize (`ParkingSummary`, `availability`, `price`, `fieldStatus`, `sourceAsOf`) khớp record trên nhánh SPARK-272.
- Chatbot không tự tính chỗ trống: chỉ hiển thị `availableCount` do Operations trả, coi `null` là chưa xác định, và từ chối số âm.
- Thẻ dữ liệu cá nhân được backend gọi thẳng service sở hữu bằng JWT của người dùng, không qua AI.
- Chatbot không có tool ghi nào (D01).
- `OwnReservationHosting`: em chỉ gửi caller/registration/replacement để Operations quyết định, không tự xóa.

## 4. Phần còn lại của Checkpoint A (em gửi ở bản sau)

| Mục handoff §11 | Trạng thái |
|---|---|
| 1. Branch, diff, dependency | ✅ Mục 1.1 ở trên |
| 2. Ma trận API + intent/role | Đang soạn |
| 3. File plan A–D (code chatbot và code dùng chung FE) | Đang soạn; phần C chờ hướng của mục 1.2 |
| 4. Luồng dữ liệu privacy | ✅ Mục 2.1 ở trên (bản đầu); trace `OwnReservationHosting` gửi sau |
| 5. Test plan và lệnh chạy thật | Chưa chạy, sẽ ghi rõ mock hay stack thật |
| 6. D04 (route, quyền, schema của phiên đỗ, hóa đơn, thanh toán) | Sau core MVP theo D06; sẽ xác minh JWT role (`DRIVER` / `driver`) với owner |

## 5. Tóm tắt điều em cần anh trả lời

1. Mục 1.1: đã giải quyết — SPARK-272 vào `develop` (PR #122) và đã merge vào nhánh chatbot (`4bbe87c5`), không cần chốt thêm.
2. Mục 1.2: điều phối FE booking owner cung cấp entry point mở `BookingFlow` theo `siteId` + prefill.
3. Xác nhận cho làm phần privacy (mục 2.1) trước hoặc song song với Checkpoint B.
