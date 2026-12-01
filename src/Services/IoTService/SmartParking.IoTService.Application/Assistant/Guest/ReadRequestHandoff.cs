using SmartParking.IoTService.Application.Assistant.Chat;

namespace SmartParking.IoTService.Application.Assistant.Guest;

// Used only after sensitive-input checks and, for Driver chat, authorized read dispatch.
internal static class ReadRequestHandoff
{
    internal static GuestReply? Reply(Guid requestId, string question, string role, bool en, PublicKnowledge knowledge)
    {
        var text = ReadTools.Normalize(question);
        if (!ReadTools.CanRead(text)) return null;
        // The search parser also recognises broad prefixes such as "bai". Published policy
        // and operational questions using those words keep their existing deterministic route.
        var intent = GuestFaqPresentation.Resolve(question, knowledge.Articles)?.Intent ??
            GuestIntents.Resolve(question, knowledge.Articles, guestPolicyHelp: true);
        if (!ReadTools.IsReservationRead(text) && !ReadTools.IsVehicles(text) && intent is not ("dynamic" or "unknown")) return null;
        var reply = ReadTools.IsReservationRead(text)
            ? BusinessDataHandoff.PersonalReservations(en)
            : ReadTools.IsVehicles(text)
                ? new GuestReply(requestId, "system", "handoff", en
                    ? role == "guest"
                        ? "Use the account and workspace authorized for the record. Sign in if needed. This chat cannot read personal records or create a booking. Use your Driver account for registered vehicles."
                        : "Open the record in the workspace your account can access. I cannot retrieve that record in this chat."
                    : role == "guest"
                        ? "Hãy đăng nhập nếu cần, rồi mở màn hình chứa bản ghi bằng tài khoản được cấp quyền. Chat này không đọc dữ liệu cá nhân hoặc tạo đặt chỗ. Dùng tài khoản Driver để xem xe đã đăng ký."
                        : "Bạn hãy mở bản ghi trong màn hình nghiệp vụ được cấp quyền cho tài khoản này. Trợ lý chưa thể tra cứu bản ghi đó trong chat.", [], [], [])
                : new GuestReply(requestId, "system", "clarification", en
                    ? "I cannot verify live parking availability or prices in chat. Choose Find parking, sign in as a Driver and open Search Parking."
                    : "Mình chưa thể xác nhận chỗ trống hoặc giá trực tiếp. Để tìm chỗ, chọn Find parking, đăng nhập bằng tài khoản Driver rồi mở Search Parking.", [], [], []);
        return reply with { RequestId = requestId, Actions = role == "guest" && reply.Outcome == "handoff" ? [new("login")] : [] };
    }
}
