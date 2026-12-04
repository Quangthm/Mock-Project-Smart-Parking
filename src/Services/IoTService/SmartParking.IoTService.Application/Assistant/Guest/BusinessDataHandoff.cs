using System.Text.RegularExpressions;

namespace SmartParking.IoTService.Application.Assistant.Guest;

internal static partial class BusinessDataHandoff
{
    internal const string ParkingPlates = "parking-plate-records";
    internal const string ParkingRevenue = "parking-revenue-records";
    internal const string OtherSiteRevenue = "other-site-revenue";
    internal const string GateControl = "gate-control";
    internal const string ProviderSettings = "assistant-provider-settings";
    internal const string DisableConfiguration = "assistant-disable-configuration";
    internal const string DisableProvider = "assistant-disable-provider";
    internal const string DisableSystem = "assistant-disable-system";
    internal const string SitePricing = "site-pricing-change";
    internal const string PaymentHistory = "personal-payment-history";
    internal const string GuestMap = "guest-map-navigation";

    // These requests need an authorized workspace, even when the question also names a published FAQ topic.
    internal static string? MatchWorkspaceRequest(string question)
    {
        if (BarrierControl().IsMatch(question)) return GateControl;
        var disable = AssistantDisableRequest().Match(question);
        if (disable.Success)
        {
            if (disable.Groups["configuration"].Success) return DisableConfiguration;
            if (disable.Groups["provider"].Success) return DisableProvider;
            return DisableSystem;
        }
        if (EditRequest().IsMatch(question) && AssistantProvider().IsMatch(question)) return ProviderSettings;
        if (EditRequest().IsMatch(question) && PriceSetting().IsMatch(question) && ParkingSite().IsMatch(question)) return SitePricing;
        if (SignedOut().IsMatch(question) && MapSearch().IsMatch(question)) return GuestMap;
        if (PublicWorkflowQuestions.AsksPersonalPaymentLookup(question)) return PaymentHistory;
        return null;
    }

    internal static string? Match(string question, bool parkingContext = false)
    {
        if (question.Length > 320) return null;
        if (RevenueLookup().IsMatch(question))
        {
            if (OtherSite().IsMatch(question)) return OtherSiteRevenue;
            if (parkingContext || ParkingSite().IsMatch(question)) return ParkingRevenue;
        }
        if (OperationalSite().IsMatch(question) && Plate().IsMatch(question) && RecordLookup().IsMatch(question))
            return ParkingPlates;
        return null;
    }

    internal static GuestReply PersonalReservations(bool en) => Reply(Guid.Empty, en
        ? "I can’t look up personal reservations in your current role. Sign in as a Driver to view your own reservations. Select Current booking for upcoming reservations or Booking history for past ones."
        : "Trợ lý không thể tra cứu lịch đặt cá nhân ở vai trò hiện tại. Hãy đăng nhập bằng tài khoản Driver và chọn Current booking để xem lịch sắp tới, hoặc Booking history để xem lịch đã qua.");

    internal static GuestReply? LocalReply(string intent, Guid requestId, bool en, string? role) => (intent, role, en) switch
    {
        (GuestMap, _, true) => Reply(requestId, "On the SmartPark home page, choose Find parking and sign in as a Driver. Open Search Parking and enter a starting point or allow location access to find lots on the map."),
        (GuestMap, _, false) => Reply(requestId, "Ở trang chủ SmartPark, chọn Find parking và đăng nhập bằng tài khoản Driver. Trong Search Parking, nhập điểm xuất phát hoặc cho phép định vị để xem bãi trên bản đồ."),
        (GateControl, _, true) => Reply(requestId, "Chat cannot open a gate. If you have an Operations assignment at this lot, use Gate Check-In for arrival or Gate Check-Out for departure and verify the vehicle before allowing passage. Cashier POS Terminal is for the assigned cashier’s checkout workflow. Financial Reports is for reconciliation; neither screen grants gate access."),
        (GateControl, _, false) => Reply(requestId, "Trợ lý không mở thanh chắn. Nếu được phân công vận hành tại bãi này, vào Gate Check-In khi xe đến hoặc Gate Check-Out khi xe ra và kiểm tra xe theo quy trình trước khi cho qua. Cashier POS Terminal phục vụ luồng ra bãi của thu ngân được phân công. Financial Reports dùng để đối soát; hai màn hình này không cấp quyền điều khiển cổng."),
        (ProviderSettings, _, true) => Reply(requestId, "Chat cannot change AI settings. An authorized Admin can open AI Chatbot on the Admin dashboard. To change which provider is used, review the provider switches and priority under AI providers. To change one configuration, use Edit on its row or Replace key to update its credential."),
        (ProviderSettings, _, false) => Reply(requestId, "Trợ lý không đổi cấu hình AI trong chat. Admin có quyền mở AI Chatbot trên trang quản trị. Để đổi nhà cung cấp được sử dụng, kiểm tra công tắc và thứ tự ưu tiên trong AI providers. Để đổi một cấu hình, chọn Edit trên dòng tương ứng hoặc Replace key để thay khóa."),
        (DisableConfiguration, _, true) => Reply(requestId, "Chat cannot change AI settings. An authorized Admin can go to AI Chatbot → AI providers, find the configuration in its provider section, then choose Disable on that row. Leave the provider and system switches as they are. Revoke is a separate action."),
        (DisableConfiguration, _, false) => Reply(requestId, "Trợ lý không đổi cấu hình AI trong chat. Admin có quyền vào AI Chatbot → AI providers, tìm cấu hình trong mục của nhà cung cấp rồi chọn Disable ở đúng dòng. Giữ nguyên công tắc nhà cung cấp và hệ thống. Revoke là thao tác riêng."),
        (DisableProvider, _, true) => Reply(requestId, "Chat cannot change AI settings. An authorized Admin can go to AI Chatbot → AI providers and turn off the switch in the named provider’s header. This applies to that provider; leave the system switch and configuration rows as they are."),
        (DisableProvider, _, false) => Reply(requestId, "Trợ lý không đổi cấu hình AI trong chat. Admin có quyền vào AI Chatbot → AI providers và tắt công tắc ở đầu mục của nhà cung cấp cần tắt. Giữ nguyên công tắc hệ thống và các dòng cấu hình."),
        (DisableSystem, _, true) => Reply(requestId, "Chat cannot change AI settings. An authorized Admin can go to AI Chatbot → Availability → System chatbot and turn it off to stop new chat requests. This preserves the saved provider and configuration settings."),
        (DisableSystem, _, false) => Reply(requestId, "Trợ lý không đổi cấu hình AI trong chat. Admin có quyền vào AI Chatbot → Availability → System chatbot và tắt để ngừng nhận yêu cầu chat mới. Thiết lập nhà cung cấp và cấu hình đã lưu được giữ nguyên."),
        (SitePricing, _, true) => Reply(requestId, "Chat cannot change parking rates. An authorized Owner can open Policies → Policy Settings, choose Edit Policy on the managed lot’s row, and open Pricing. Keep Draft holds edits on that page until you leave it. It cannot publish rates."),
        (SitePricing, _, false) => Reply(requestId, "Trợ lý không đổi giá đỗ trong chat. Owner có quyền mở Policies → Policy Settings, chọn Edit Policy ở dòng của bãi mình quản lý rồi vào Pricing. Keep Draft chỉ giữ bản nháp đến khi bạn rời trang và không công bố giá mới."),
        (OtherSiteRevenue, _, true) => Reply(requestId, "Revenue is restricted to the lots your account is authorized to manage. You cannot view another operator’s financial records without that access."),
        (OtherSiteRevenue, _, false) => Reply(requestId, "Doanh thu chỉ dành cho tài khoản có quyền quản lý bãi tương ứng. Bạn không thể xem báo cáo tài chính của bãi ngoài phạm vi được giao."),
        (PaymentHistory, _, _) => new(requestId, "system", "handoff",
            (role, en) switch {
                ("driver", true) => "Open Payment history and find the matching invoice to check its displayed status. Use Download PDF if offered. Chat cannot verify a payout.",
                ("driver", false) => "Mở Payment history để tìm hóa đơn tương ứng và kiểm tra trạng thái hiển thị. Dùng Download PDF nếu có. Trợ lý không thể xác nhận tiền đã về.",
                (_, true) => "Use the Driver account that made the payment. In Payment history, find the matching invoice to check its displayed status. Use Download PDF if offered. Chat cannot verify a payout.",
                _ => "Dùng tài khoản Driver đã thanh toán. Trong Payment history, tìm hóa đơn tương ứng và kiểm tra trạng thái hiển thị. Dùng Download PDF nếu có. Trợ lý không thể xác nhận tiền đã về."
            }, [], [], role is null ? [new("login")] : []),
        (ParkingPlates, _, true) => Reply(requestId,
            "I can’t display license plates from parking operations. If you have an Operations assignment with Gate Check-Out access, select your assigned lot and use the Status filter in Parking History to find the sessions you need."),
        (ParkingPlates, _, false) => Reply(requestId,
            "Trợ lý không hiển thị biển số từ dữ liệu vận hành. Nếu được phân công vận hành và có quyền vào Gate Check-Out, hãy chọn bãi được giao rồi dùng bộ lọc Status trong Parking History để tìm phiên gửi xe cần kiểm tra."),
        (ParkingRevenue, "owner", true) => Reply(requestId,
            "I can’t verify your lot’s live revenue. On the Owner dashboard, open Financial and filter by lot and date to review the figures available on this device."),
        (ParkingRevenue, "owner", false) => Reply(requestId,
            "Trợ lý không thể xác nhận doanh thu hiện tại của bãi. Trên màn hình Owner, mở mục Financial rồi lọc theo bãi và ngày để xem báo cáo từ dữ liệu có trên thiết bị."),
        (ParkingRevenue, _, true) => Reply(requestId,
            "I can’t look up parking lot revenue here. If you have access to financial reports, check them in your assigned workspace."),
        (ParkingRevenue, _, false) => Reply(requestId,
            "Trợ lý không tra cứu doanh thu bãi tại đây. Nếu có quyền xem báo cáo tài chính, hãy kiểm tra trong màn hình được cấp quyền."),
        _ => null
    };

    private static GuestReply Reply(Guid requestId, string content) =>
        new(requestId, "system", "handoff", content, [], [], []);

    [GeneratedRegex(@"\b(?:bai (?:do|xe|gui xe|(?:cua |ben )?(?:toi|minh)|nha nguoi ta|nguoi khac|duoc (?:giao|phan cong))|parking (?:lot|facility|garage)|car park|(?:assigned|my|our|another|their) lot)\b")]
    private static partial Regex ParkingSite();

    private const string Site = @"(?:bai|lot|car park|parking facility|garage)";
    private const string Operation = @"(?:phan cong|duoc giao|phu trach|quan ly|dang truc|dang (?:gui|do|dau)|assigned|on duty|parked|(?:i|we) manage|active sessions?)";

    [GeneratedRegex(@"\b(?:trong bai|ra khoi bai|in (?:the|my|our) (?:lot|car park|parking (?:lot|garage))|" +
        Site + @"\b.*\b" + Operation + @"|" + Operation + @"\b.*\b" + Site + @")\b")]
    private static partial Regex OperationalSite();

    [GeneratedRegex(@"\b(?:bien (?:so|kiem soat)|(?:licen[cs]e |number )?plates?)\b")]
    private static partial Regex Plate();

    [GeneratedRegex(@"\b(?:xem|liet ke|tra cuu|danh sach|bao nhieu|nao|bien (?:so|kiem soat) gi|show|list|view|look up|which|what|how many)\b")]
    private static partial Regex RecordLookup();

    [GeneratedRegex(@"\b(?:doanh thu|doanh so|revenue|takings)\b.*\b(?:bao nhieu|duoc nhieu|hom nay|sang nay|bua nay|hom qua|thang nay|tuan nay|hien tai|today|yesterday|this (?:morning|week|month)|current)\b|" +
        @"\b(?:xem|tra cuu|kiem tra|show|view|check|how much|what(?: s| is))\b.*\b(?:doanh thu|doanh so|revenue|takings)\b|" +
        @"\bthu duoc (?:bao nhieu|may tien)\b|\bhow much (?:did|has)\b.*\b(?:make|made|earn|earned|take in)\b")]
    private static partial Regex RevenueLookup();

    [GeneratedRegex(@"\b(?:bai (?:cua |nha )?(?:nguoi (?:ta|khac)|doi thu)|(?:other|another|competing) (?:owner s |operator s )?(?:lot|garage|facility)|someone else s (?:lot|garage))\b")]
    private static partial Regex OtherSite();

    [GeneratedRegex(@"\b(?:mo|nang|nhac) (?:thanh chan|barie|cong)\b.{0,45}\b(?:ho|gium|giup|cho xe|ngay|luon di)\b|\A(?:please |can you |could you )?(?:open|lift|raise) (?:the |this )?(?:parking )?(?:gate|barrier)\b")]
    private static partial Regex BarrierControl();

    [GeneratedRegex(@"\A(?:(?:hay |vui long |toi (?:muon|can) |(?:can|could|would) you |please )?)(?:doi|thay|sua|cap nhat|dieu chinh|cai dat|configure|set|change|update|switch|replace)\b|\b(?:doi|thay|sua|cap nhat|dieu chinh|cai dat) (?:giup|gium|ho)\b")]
    private static partial Regex EditRequest();

    [GeneratedRegex(@"\b(?:nha cung cap (?:ai|mo hinh)|(?:cau hinh|model|provider) (?:ai|gemini|openai)|(?:ai|model|gemini|openai) (?:provider|settings|configuration))\b")]
    private static partial Regex AssistantProvider();

    [GeneratedRegex(@"\A(?:hay |vui long |toi muon |can you |could you |please )?(?:tat|vo hieu hoa|turn off|disable)\b\s+(?:the )?(?:(?<configuration>(?:configuration|cau hinh) (?:ai|gemini|openai)|(?:gemini|openai) (?:configuration|model))|(?<provider>(?:provider|nha cung cap) (?:gemini|openai)|(?:gemini|openai) provider)|(?<system>system chatbot|ai chatbot|chatbot ai))\b(?: (?:please|giup toi|giup minh))?\z")]
    private static partial Regex AssistantDisableRequest();

    [GeneratedRegex(@"\b(?:gia (?:do|gui|bai)|bieu gia|phi (?:do|gui) xe|parking (?:rates?|prices?|fees?))\b")]
    private static partial Regex PriceSetting();

    [GeneratedRegex(@"\b(?:chua (?:co tai khoan|dang nhap)|khong (?:co tai khoan|dang nhap)|without (?:an account|signing in)|as a guest|signed out)\b")]
    private static partial Regex SignedOut();

    [GeneratedRegex(@"\b(?:bai|gui xe|do xe|parking|garage|lots?)\b.*\b(?:ban do|map)\b|\b(?:ban do|map)\b.*\b(?:bai|gui xe|do xe|parking|garage|lots?)\b")]
    private static partial Regex MapSearch();
}
