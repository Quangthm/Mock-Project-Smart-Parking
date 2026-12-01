using System.Text.RegularExpressions;
using SmartParking.IoTService.Application.Assistant.Chat;
using SmartParking.IoTService.Application.Assistant.Guest;

namespace SmartParking.IoTService.Application.Assistant.Knowledge;

internal static class KnowledgeChatLocalGuidance
{
    internal static GuestReply? Reply(Guid id, string question, string role, bool en)
    {
        var text = ReadTools.Normalize(AnswerLanguage.Question(question));
        string? reply = null;
        if (Regex.IsMatch(text, @"\b(?:dat cho giup|dat luon giup|dat giup|(?:book|reserve)\b.{0,45}for me)\b"))
        {
            var route = role == "driver" ? "Search Parking" : en
                ? "a separate Driver account → Search Parking" : "tài khoản Driver riêng → Search Parking";
            reply = en ? $"Chat cannot book or confirm a parking spot for you. For your own parking, use {route}."
                : $"Chat không đặt chỗ hoặc xác nhận đặt chỗ thay bạn. Để gửi xe cá nhân, dùng {route}.";
        }
        else if (Regex.IsMatch(text, @"\b(?:goi thang|monthly (?:parking )?pass)\b") &&
            Regex.IsMatch(text, @"\b(?:mua|buy|purchase)\b") &&
            Regex.IsMatch(text, @"\b(?:can gi|dieu kien|need|requirements?)\b") &&
            !Regex.IsMatch(text, @"\b(?:huy|hoan|cancel\w*|refund\w*|dong cua|clos\w*)\b"))
        {
            reply = en
                ? "To buy a monthly pass, use a Driver account: first register your vehicle in My Vehicles, then open Booking → Passes. The facility must offer the corresponding pass product. Chat cannot purchase or activate a pass."
                : "Để mua gói tháng, cần xe đã đăng ký trong My Vehicles; dùng tài khoản Driver, mở Booking → Passes. Bãi phải bật sản phẩm gói tương ứng. Chat không mua hoặc kích hoạt gói thay bạn.";
        }
        else if (role == "operator" && Regex.IsMatch(text, @"\b(?:xe vao|cho xe ra|camera doc sai bien so|camera.{0,25}(?:wrong|incorrect) plate)\b"))
        {
            reply = en
                ? "Chat cannot operate the gate. In your assigned Operator workspace use Parking Operations → Gate Check-In for entry or Parking Operations → Gate Check-Out for exit; verify the vehicle and correct any misread plate under the lot's procedure before allowing passage."
                : "Chat không thao tác cổng. Trong khu làm việc Operator của bãi được giao, dùng Parking Operations → Gate Check-In cho xe vào hoặc Parking Operations → Gate Check-Out cho xe ra; kiểm tra xe và xử lý biển số đọc sai theo quy trình bãi trước khi cho qua.";
        }
        return reply is null ? null : new(id, "system", "handoff", reply, [], [], []);
    }
}
