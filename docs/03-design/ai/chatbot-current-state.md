# SmartPark AI Chatbot — Tổng quan hiện trạng

Cập nhật **29/11/2026** · Nhánh `cleanup-ai-chatbot` · Dành cho leader. Chi tiết kỹ thuật xem [chatbot-design.md](chatbot-design.md) và [chatbot-roadmap.md](chatbot-roadmap.md).

## Tóm tắt

- Chatbot hiện là **trợ lý hỏi đáp (FAQ) có hiểu vai trò người dùng**, cộng một số **tra cứu chỉ đọc** cho Driver (xe, lịch đặt, tìm bãi).
- Chatbot **không thực hiện thao tác** nào: không đặt chỗ, hủy, thanh toán, hay sửa dữ liệu. Đây là đúng yêu cầu: chatbot chỉ chuẩn bị, người dùng xác nhận trên màn hình thường.
- Việc lớn còn thiếu: **chat → mở form đặt chỗ đã điền sẵn**. Backend đặt chỗ (SPARK-273) đã có, nên phần này đã có thể làm.
- Cần leader chốt **4 quyết định** (mục 6) trước khi mở rộng. Mục 7 ghi rõ việc nào cần phối hợp với thành viên nào.

## 1. Chatbot là gì, ai dùng

| Vai trò | Dùng được |
|---|---|
| Khách (chưa đăng nhập) | Hỏi đáp về chính sách đặt chỗ, hủy/hoàn tiền, loại xe, gói tháng/năm, cách dùng app |
| Driver | Hỏi đáp + lưu lịch sử chat; xem xe và lịch đặt của mình; tìm bãi; tạo bản nháp đặt chỗ để xem lại |
| Owner, Admin | Hỏi đáp + lịch sử, được chỉ đúng màn hình quản lý. Admin cấu hình AI (provider, key, model, bật/tắt) |
| Operator | Hỏi đáp công khai, được chỉ màn hình của Operator |

Với yêu cầu nằm ngoài khả năng (đặt chỗ, hủy, giá hiện tại, doanh thu...), chatbot nói rõ giới hạn và **chỉ sang đúng màn hình** của vai trò đó.

## 2. Kiến trúc tổng quát

```mermaid
flowchart LR
    U[Người dùng<br/>widget chat trên web] --> A[Assistant API<br/>trong IoTService]
    A --> G{Phân loại câu hỏi}
    G -->|chứa OTP, mật khẩu, thẻ...| X[Từ chối, không gửi AI]
    G -->|Driver hỏi xe / lịch đặt / tìm bãi| R[Tra cứu chỉ đọc]
    G -->|câu hỏi thông thường| L[AI trả lời<br/>Gemini hoặc OpenAI]
    R --> S1[UserService: xe]
    R --> S2[Operations: lịch đặt, tìm bãi]
    L --> K[Tài liệu đã duyệt<br/>+ danh mục màn hình theo vai trò]
    A --> D[(IoT DB: cấu hình AI,<br/>lịch sử hội thoại)]
```

**Nguyên tắc thiết kế:**
- **AI chỉ trả lời từ tài liệu đã duyệt** (21 bài, có kiểm tra toàn vẹn bằng hash). Không tự bịa chính sách, giá hay màn hình.
- **Dữ liệu cá nhân không đi qua AI.** Tra cứu xe, lịch đặt được backend gọi thẳng service sở hữu bằng JWT của người dùng, rồi trả về dạng thẻ. Mật khẩu, OTP, thẻ bị chặn trước khi gọi AI.
- **Mỗi service giữ dữ liệu của mình.** Chatbot chỉ đọc qua API được phép, không đọc DB của service khác.
- **Có lớp kiểm soát câu trả lời của AI**: kiểm tra nguồn, kiểm tra màn hình có đúng vai trò không, chặn câu kiểu "tôi đã hủy giúp bạn", cho AI viết lại 1 lần, rồi mới dùng câu dự phòng.
- **Chịu lỗi provider**: nhiều key/model theo thứ tự ưu tiên, tự chuyển key khi lỗi, có giới hạn thời gian. Khi AI không phản hồi thì báo "trợ lý đang tạm thời bận".

## 3. Một câu hỏi được xử lý thế nào

1. Kiểm tra đăng nhập, vai trò, giới hạn số lượt gửi, và chatbot có đang bật không.
2. Phân loại câu hỏi:
   - Có thông tin nhạy cảm → từ chối.
   - Driver hỏi dữ liệu của mình → gọi UserService/Operations, trả thẻ dữ liệu.
   - Còn lại → gửi AI kèm tài liệu, danh mục màn hình theo vai trò và vài lượt chat gần nhất.
3. Kiểm tra câu trả lời của AI. Sai thì cho viết lại 1 lần, vẫn sai thì dùng bài tài liệu gốc.
4. Lưu lịch sử (riêng theo từng tài khoản) và trả kết quả.

## 4. Đã có và còn thiếu

| Năng lực | Trạng thái | Ghi chú |
|---|---|---|
| Hỏi đáp FAQ theo vai trò | ✅ Có | Còn yếu với câu mơ hồ và câu hỏi hai ý |
| Lịch sử hội thoại, khôi phục khi mất mạng | ✅ Có | Riêng theo tài khoản |
| Admin cấu hình AI (key mã hóa, nhiều key, test kết nối) | ✅ Có | |
| Driver xem xe, lịch đặt | ✅ Có, mặc định tắt | Chỉ hiểu một số mẫu câu cố định |
| Tìm bãi | ⚠️ Một phần | Người dùng phải gõ tọa độ. Chưa biết bãi còn chỗ hay không |
| Bản nháp đặt chỗ | ⚠️ Một phần | Chỉ để xem lại, chưa nối với dữ liệu thật và chưa mở form đặt chỗ |
| **Chat → form đặt chỗ điền sẵn** | ❌ Chưa có | Việc chính tiếp theo |
| Xem phiên đỗ, hóa đơn, trạng thái thanh toán | ❌ Chưa có | API đã có ở Operations/Payment |
| Chuyển sang người hỗ trợ (ticket) | ❌ Chưa có | Chưa có API ticket cho Driver |
| Hủy, gia hạn, hoàn tiền, thêm/sửa xe qua chat | Không làm (đúng phạm vi) | Chỉ dẫn sang màn hình thường |
| Công cụ riêng cho Owner/Operator/Admin | Để sau | Hiện chỉ có hỏi đáp |

## 5. Hạn chế hiện tại

- **Tìm bãi bắt nhập tọa độ**: thiết kế cũ chọn không dùng GPS hay đổi địa chỉ sang tọa độ khi chưa duyệt, nên người dùng thật gần như không dùng được qua chat.
- **Nhận diện câu tra cứu còn cứng**: "Xe của tôi" thì hiểu, nhưng "Tôi có mấy xe?" hay "lịch đặt ngày 1/12" thì không.
- **Tra cứu mặc định tắt**, mỗi môi trường phải tự bật và cấu hình kết nối HTTPS.
- **Phụ thuộc quota của provider AI**: hết quota thì chatbot chỉ trả câu "đang bận".
- **Tài liệu đang lạc hậu so với code**: roadmap vẫn ghi đặt chỗ bị chặn chờ SPARK-273, trong khi các API đặt chỗ đã có. Contract S01 cần cập nhật theo API thật.
- Đặt chỗ theo slot cụ thể hiện chỉ hỗ trợ ô tô (giới hạn của module đặt chỗ, không riêng chatbot).

## 6. Quyết định cần leader chốt

1. **Phạm vi thao tác qua chat** (AI-DEP-01): giữ như hiện tại (chỉ chuẩn bị đặt chỗ, còn lại chỉ dẫn màn hình), hay mở thêm thêm xe, hủy lịch đặt?
2. **Tìm bãi**: có cho chat dùng vị trí hiện tại (có hỏi đồng ý) và/hoặc tìm theo tên, địa chỉ bãi không? Cách tìm theo tên cần Facility thêm API.
3. **Điền sẵn form đặt chỗ từ chat**: thống nhất dữ liệu truyền sang form (bãi, giờ, xe), thời gian sống của bản nháp, và bên làm (IoT + FE đặt chỗ).
4. **Mở rộng tra cứu** sang phiên đỗ, hóa đơn, trạng thái thanh toán: cần owner Operations/Payment đồng ý.

## 7. Đề xuất thứ tự làm tiếp và ảnh hưởng tới thành viên khác

Người phối hợp ghi theo lịch sử commit của phần code liên quan. Leader điều chỉnh nếu phân công thực tế khác.

| # | Việc | Ảnh hưởng | Phần phải sửa ngoài chatbot | Cần phối hợp với |
|---|---|---|---|---|
| 1 | Cập nhật roadmap và contract S01 theo API đặt chỗ thật | 🟡 Chỉ cần review | Không sửa code. S01 §15–17 mô tả API của Operations nên cần người viết API xem lại. Dọn `OwnReservationHosting` (code thừa ở Operations) phải chờ owner Operations xác nhận | Quangthm (Operations, đặt chỗ) |
| 2 | Chat → form đặt chỗ điền sẵn | 🔴 Có sửa code người khác | Thêm prop tùy chọn nhận dữ liệu điền sẵn vào `BookingFlow.tsx`, có thể cả `DriverDashboard.tsx`, `FindParking.tsx`. Đây là luồng đặt chỗ, thanh toán đang chạy thật | Minh Pham, Quangthm (FE đặt chỗ) |
| 3a | Tìm bãi bằng nút "Dùng vị trí hiện tại" | 🟢 Không | Chỉ sửa phía chatbot, vẫn gọi `/api/parking-search` như cũ. Cần leader duyệt vì đổi quyết định đã ghi trong S01/S06 | Leader |
| 3b | Tìm bãi theo tên hoặc địa chỉ | 🔴 Có sửa code người khác | Thêm tham số tìm kiếm vào API catalogue của Facility, có thể cả `/api/parking-search` của Operations | LongVNT060206, Quangthm (Facility/Operations) |
| 4 | Thêm tra cứu phiên đỗ, hóa đơn, trạng thái thanh toán | 🟡 Không sửa code, cần đồng ý và kiểm tra | Code mới nằm ở chatbot. Cần owner đồng ý cho chatbot gọi API của họ, và kiểm tra API nhận JWT chatbot chuyển tiếp (Payment phân quyền theo `DRIVER` viết hoa, chatbot dùng `driver`) | Vũ Minh Tiến, LongVNT060206 (phiên đỗ); VanNT (hóa đơn, thanh toán) |
| 5 | Cải thiện nhận diện câu hỏi, chất lượng trả lời, gỡ pipeline cũ | 🟢 Không | Chỉ trong Assistant (IoTService) và test của nó | Không |
| 6 | Để sau: ticket hỗ trợ, hủy lịch đặt qua chat | 🔴 Cần API mới | Notification & Audit cần API tạo ticket cho Driver; Operations cần API hủy lịch đặt | VanNT (Notification & Audit), Quangthm (Operations) |

**Có thể làm ngay, không chờ ai:** việc 5, và việc 3a sau khi leader duyệt.

**Nên trao đổi trước khi làm:** việc 2. Đề xuất chỉ thêm một prop tùy chọn vào `BookingFlow`, không đổi logic hiện có, để giữ rủi ro thấp cho luồng đặt chỗ.

**File dùng chung nhưng chỉ phục vụ chatbot:** `compose.assistant.yml`, `.env.example` (nhóm `Assistant__*`), `scripts/setup-assistant-docker.ps1`. Sửa các phần này không ảnh hưởng service khác, chỉ cần ghi rõ trong PR. Danh mục màn hình `role-navigation.md` phải khớp nhãn trên FE, nên khi ai đổi nhãn màn hình thì cần báo để cập nhật.

## Phụ lục: vị trí trong mã nguồn

| Phần | Vị trí |
|---|---|
| Widget chat, bản nháp đặt chỗ | `FE/src/components/chat/`, `FE/src/lib/assistantBookingPreview.ts` |
| Màn hình Admin → AI Chatbot | `FE/src/roles/admin/setting/AssistantSettings.tsx` |
| Assistant backend | `src/Services/IoTService/` (API, Application/Assistant, Infrastructure, Persistence) |
| Tài liệu đã duyệt cho AI | `docs/03-design/ai/smartparkdocker/knowledge/0.4.1/` |
| Danh mục màn hình theo vai trò, prompt | `src/Services/IoTService/SmartParking.IoTService.Application/Assistant/Navigation/` |
| Bật pipeline mới / tra cứu | `.env`: `Assistant__Faq__Pipeline=llm`, `Assistant__Reads__*__Enabled=true` |
