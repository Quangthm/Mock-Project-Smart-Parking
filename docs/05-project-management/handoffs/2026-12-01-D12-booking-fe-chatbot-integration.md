# D12 Shared Booking Entry — Handoff giữa Booking FE và AI Chatbot

**Ngày bàn giao** 01/12/2026 · **Tích hợp thử** 03/12/2026 · **Demo** 04/12/2026

**Booking FE triển khai điểm mở form dùng chung. AI Chatbot chuẩn bị nháp và gọi điểm mở form khi user bấm nút.** Lead đã duyệt hướng D12 và phân công ownership. Tên callback, mã kết quả và cách mở Grid dưới đây là đề xuất cần Booking FE chốt. Trên `fe-v2.3` tại `27053eab8`, callback chưa có để tích hợp.

## Phân công

| Bên | Việc cần triển khai |
|---|---|
| **Booking FE** | Export kiểu dữ liệu từ `FE/src/lib/bookingEntry.ts`, truyền callback từ `DriverDashboard.tsx`, resolve site và slot từ Facility, mở `BookingFlow.tsx` với prefill đã kiểm tra. Booking FE sở hữu điểm nối `FindParking` và kiểm tra lại luồng đặt chỗ hiện tại. |
| **AI Chatbot** | Nối callback vào `FE/src/components/chat/DriverChatbot.tsx`. Lấy `siteId` từ kết quả `/api/parking-search` mà user bấm **Chọn bãi**. Chỉ gửi `vehicleId` nếu user đã chọn CAR của họ từ `/api/vehicles`. Quản lý hạn nháp 15 phút, xử lý kết quả và gọi callback khi user bấm **Mở form đặt chỗ**. |

## Hợp đồng tích hợp đề xuất

`FE/src/lib/bookingEntry.ts` export `BookingEntryIntent` và `BookingEntryResult`. `DriverDashboard` truyền prop `openBookingEntry(intent: BookingEntryIntent): Promise<BookingEntryResult>` vào `DriverChatbot`. Chatbot import kiểu dữ liệu và gọi callback từ props.

```tsx
import type { BookingEntryIntent } from "../../lib/bookingEntry"

// Trong handler của CTA, sau khi xác nhận nháp vẫn còn hạn.
const intent: BookingEntryIntent = {
  siteId: "11111111-1111-4111-8111-111111111111", // ID minh họa
  vehicleType: "CAR",
  startAt: "2026-12-03T09:00:00+07:00",
}
const result = await openBookingEntry(intent)
```

| Input | Xử lý đề xuất |
|---|---|
| `siteId: string` | Bắt buộc. Resolve theo ID và mở đúng bãi đã chọn. |
| `vehicleType: "CAR"` | Bắt buộc. Form đặt chỗ hiện hỗ trợ CAR. |
| `vehicleId?: string` | Đối chiếu lại với danh sách CAR của Driver hiện tại từ `/api/vehicles`. ID sai thì để trống và yêu cầu chọn lại. Nếu không gửi ID, dùng mặc định hiện có của form. |
| `startAt?: string`, `endAt?: string` | Nhận ISO có offset, ví dụ `+07:00`. Giữ nguyên thời điểm khi đổi sang giờ cục bộ của thiết bị. Điền từng mốc hợp lệ, để trống mốc thiếu hoặc sai. Giờ đến phải ở tương lai và giờ đi phải sau giờ đến để tiếp tục đặt chỗ. |

Payload chỉ gồm các field trên. Chatbot giữ trạng thái nháp và hạn 15 phút ở phía mình. Khi hết hạn, yêu cầu user xem lại nháp trước khi gọi. Form lấy actor từ phiên Driver hiện tại. Nếu phiên thay đổi trong lúc đọc site hoặc xe, hủy lần mở đó. User chủ động bấm lại sau khi đăng nhập. Việc mở form chỉ đọc dữ liệu. User chọn slot, xem quote mới và xác nhận trong `BookingFlow`.

| Kết quả đề xuất | Cách phản hồi |
|---|---|
| `opened` | Form đã mở. `warnings` theo field cho xe hoặc giờ đã gửi nhưng không hợp lệ. Form hướng dẫn user chọn hoặc nhập lại. |
| `site_not_found` | ID sai hoặc Facility không tìm thấy bãi. Yêu cầu chọn lại bãi. |
| `site_unavailable` | Bãi thiếu dữ liệu CAR đủ điều kiện để mở bộ chọn slot. Yêu cầu chọn bãi khác. |
| `site_lookup_failed` | Lỗi mạng hoặc dịch vụ Facility. Cho phép thử lại nếu nháp còn hạn. |
| `unsupported_vehicle_type` | Yêu cầu chọn CAR. |
| `auth_required` | Yêu cầu đăng nhập Driver trước khi đọc xe hoặc mở form. |

## Nguồn resolve bãi và slot

Booking FE dùng Facility `GET /api/parking-lots/{siteId}/operational-layout?vehicleType=CAR` qua `parkingApi.operationalLayout(siteId, { vehicleType: "CAR" })`. Đối chiếu `siteId` và lấy ID slot đã đăng ký từ `slots[].slotId`. `availableCount` của `/api/parking-search` chỉ phục vụ kết quả tìm kiếm. Mapper `/api/discovery` cũ trong `FindParking` có tạo ID slot từ count, nên dữ liệu slot của D12 phải đi qua Facility và được giữ xuyên suốt bước chọn slot. Operations quyết định khả năng đặt theo khung giờ tại bước quote và admission. [Facility API client](../../../FE/src/lib/parkingApi.ts#L269) · [Mapper hiện tại](../../../FE/src/roles/driver/parking/FindParking.tsx#L62) · [Hợp đồng parking search](../../03-design/api/SPARK-272-parking-search.md)

**Booking FE cần chốt đầu vào tối thiểu cho form.** Layout trả tên bãi, tầng và slot nhưng thiếu địa chỉ, loại bãi và thông tin owner mà `ParkingLot` đang dùng. Đề xuất cho `BookingFlow` nhận dữ liệu có nguồn xác thực từ Facility, mở Grid khi thiếu metadata 3D và giữ slot Facility khi form kiểm tra lại lựa chọn. Cách này cần Booking FE duyệt trước khi sửa form. [Kiểu dữ liệu layout](../../../FE/src/lib/operationalLayout.ts#L101) · [Cách form chọn nguồn slot hiện tại](../../../FE/src/roles/driver/booking/BookingFlow.tsx#L64)

## Kiểm tra chung ngày 03/12

- **Booking FE** bàn giao chữ ký callback và mã kết quả thực tế. Hai bên thử chọn bãi thật từ chat, mở đúng form, thấy slot CAR đã đăng ký và sửa được xe hoặc giờ thiếu hoặc sai.
- **AI Chatbot** kiểm tra CTA với nháp hết hạn. Hai bên thử bãi không tìm thấy, lỗi đọc Facility, chưa đăng nhập và đổi tài khoản trong lúc mở form.
- **Booking FE** kiểm tra lại luồng `FindParking → chọn slot → quote → xác nhận/thanh toán` và đường resume reservation. Kiểm tra mở form từ chat chỉ thực hiện các thao tác đọc.
- Nếu callback chưa sẵn sàng, dùng CTA **Đi tới màn hình tìm bãi** qua `sp:dashboard-nav` với `detail: "find"`. Cách này chỉ điều hướng và chưa có prefill.

Đã đối chiếu source trên nhánh FE. Triển khai, browser smoke test và nghiệm thu tích hợp D12 còn chờ.
