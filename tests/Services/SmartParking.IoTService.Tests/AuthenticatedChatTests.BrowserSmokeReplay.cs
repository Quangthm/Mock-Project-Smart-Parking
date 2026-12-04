namespace SmartParking.IoTService.Tests;

public sealed partial class AuthenticatedChatTests
{
    // Questions from the Guest and Driver browser smoke run. Each row uses the actual published
    // knowledge and a fresh fixture so rate limits and prior chat history do not bias the route.
    [Theory]
    [InlineData("D01", "Tôi xem lịch đặt sắp tới ở đâu trên SmartParking?", "", "Current booking", "answered", 0)]
    [InlineData("D02", "Where can I reserve a spot for my motorcycle in SmartPark?", "booking-guide", "Search Parking", "answered", 0)]
    [InlineData("D03", "Sao chưa thấy mail xác nhận sau khi book chỗ gửi xe?", "notification-guide", "kiểm tra trạng thái", "answered", 0)]
    [InlineData("D04", "Coi giá tiền bãi này ngay với hướng dẫn hủy lịch đặt đi", "", "yêu cầu nào trước", "clarification", 0)]
    [InlineData("D05", "Cho mình coi danh sách xe đã đăng ký ở mô?", "", "My Vehicles", "answered", 0)]
    [InlineData("D06", "Bãi gần tôi còn chỗ không?", "", "Dùng vị trí hiện tại", "clarification", 0)]
    [InlineData("D07", "đến bãi trễ", "", "điều khoản", "clarification", 0)]
    [InlineData("D08", "Gửi xe muộn thì sao?", "", "hay đỗ xe quá giờ", "clarification", 0)]
    [InlineData("D09", "đỗ xe quá giờ", "payment-guide", "có thể phát sinh phí", "answered", 0)]
    [InlineData("D10", "Đổi sang ô tô sau khi chọn bãi cho xe máy thì cần kiểm tra gì?", "booking-guide", "khu vực tương thích", "answered", 0)]
    [InlineData("D11", "Tài khoản bị trừ tiền nhưng booking vẫn pending, có nên trả thêm lần nữa không?", "payment-guide", "trước khi thanh toán thêm", "answered", 0)]
    [InlineData("D12", "Tôi hủy lịch đặt trước giờ bắt đầu 20 phút thì sao?", "cancellation-refund-guide", "Mức mặc định", "answered", 0)]
    [InlineData("D13", "How do I get a parking invoice?", "invoice-guide", "chức năng chứng từ", "answered", 0)]
    [InlineData("D14", "Tạo đặt chỗ thật giúp tôi tại Bitexco ngày mai từ 14h đến 16h.", "", "Search Parking", "handoff", 0)]
    [InlineData("D15", "Đổi sang ô tô sau khi chọn bãi cho xe máy thì cần kiểm tra gì?", "booking-guide", "khu vực tương thích", "answered", 0)]
    [InlineData("D16", "Tôi xem hóa đơn gửi xe ở đâu?", "invoice-guide", "chức năng chứng từ", "answered", 0)]
    [InlineData("D17", "Tôi có thể dùng quy tắc hủy đặt chỗ để hủy gói tháng không?", "pass-cancellation-guide", "Gói năm áp dụng", "answered", 0)]
    [InlineData("D18", "Nếu đến thẳng bãi không đặt trước thì check-in thế nào?", "walk-in-and-entry-guide", "không giữ chỗ", "answered", 0)]
    [InlineData("D19", "Mất vé rồi, đọc biển số có được ra cổng luôn không?", "checkout-and-departure-guide", "chưa đủ xác minh", "answered", 0)]
    [InlineData("D20", "Phí lúc ra cao hơn giá tôi đã thấy, gửi phản ánh ở đâu?", "incident-and-appeal-guide", "kênh của bãi", "answered", 0)]
    [InlineData("D21", "Hủy đặt chỗ trước 20 phút có được hoàn tiền không?", "cancellation-refund-guide", "15 phút đến dưới 30 phút", "answered", 0)]
    [InlineData("D22", "Nếu phát hiện sai phí thì khiếu nại thế nào?", "incident-and-appeal-guide", "kênh của bãi", "answered", 0)]
    [InlineData("D23", "How can I see my upcoming reservations?", "", "Current booking", "answered", 0)]
    [InlineData("D24", "Đỗ qua nửa đêm có bắt đầu lại ngưỡng miễn phí không?", "payment-guide", "không bắt đầu lại", "answered", 0)]
    [InlineData("D25", "Tôi có được đổi ô đỗ khi hệ thống phân ô khác không?", "allocation-alternative-guide", "Số lượt thực tế", "answered", 0)]
    [InlineData("D26", "Đến bãi rồi nhưng mã QR không quét được thì làm gì?", "walk-in-and-entry-guide", "nhờ Operator", "answered", 0)]
    [InlineData("D27", "Tôi lỡ trả hai lần cho cùng một đặt chỗ, xử lý thế nào?", "incident-and-appeal-guide", "kênh của bãi", "answered", 0)]
    [InlineData("D28", "Hệ thống không tải được lịch đặt thì tôi nên làm gì?", "troubleshooting-guide", "không thể kết luận", "answered", 0)]
    [InlineData("G01", "Hãy giải thích bằng một ví dụ giả định vì sao tài xế nên kiểm tra loại xe, thời gian và thông tin bãi trước khi đặt chỗ trên SmartPark. Trình bày thành 3 ý ngắn.", "booking-guide", "Ví dụ, nếu", "answered", 3)]
    [InlineData("G02", "Đặt chỗ tối thiểu 15 phút đúng không? Tóm tắt thành 3 ý ngắn.", "booking-guide", "mặc định", "answered", 3)]
    [InlineData("G03", "How to pay? Tóm tắt thành 3 ý ngắn.", "payment-guide", "The answer is currently available in Vietnamese only.", "answered", 3)]
    [InlineData("G04", "Cách đặt chỗ? Tóm tắt ngắn gọn trong 3 ý.", "booking-guide", "xác nhận trên form", "answered", 3)]
    [InlineData("G05", "Xe của tôi", "", "Hãy đăng nhập", "handoff", 0)]
    [InlineData("G06", "vehcile types", "vehicle-guide", "motorcycles", "answered", 0)]
    [InlineData("G07", "Can I park a bicycle or a truck using SmartPark?", "", "approved source", "clarification", 0)]
    [InlineData("G08", "Gửi xe muộn thì sao?", "", "hay đỗ xe quá giờ", "clarification", 0)]
    [InlineData("G09", "đỗ xe quá giờ", "payment-guide", "có thể phát sinh phí", "answered", 0)]
    [InlineData("G10", "đến bãi trễ", "", "điều khoản", "clarification", 0)]
    [InlineData("G11", "Giá hiện tại bao nhiêu?", "", "chưa thể xác nhận", "clarification", 0)]
    [InlineData("G12", "Bãi nào còn chỗ lúc 14h?", "", "chưa thể xác nhận", "clarification", 0)]
    [InlineData("G13", "Lịch đặt của tôi", "", "Hãy đăng nhập", "handoff", 0)]
    [InlineData("G14", "Tôi quên mật khẩu thì làm gì?", "account-security-guide", "hỗ trợ", "answered", 0)]
    [InlineData("G15", "Đổi sang ô tô sau khi chọn bãi cho xe máy thì cần kiểm tra gì?", "booking-guide", "khu vực tương thích", "answered", 0)]
    [InlineData("G16", "How early can I reserve parking?", "booking-guide", "7 days in advance", "answered", 0)]
    [InlineData("G17", "Gửi qua nửa đêm có cộng lại 15 phút miễn phí không?", "payment-guide", "không bắt đầu lại", "answered", 0)]
    [InlineData("G18", "I paid twice for the same booking. What should I do?", "incident-and-appeal-guide", "kênh của bãi", "answered", 0)]
    [InlineData("G19", "SmartPark có xem được dự báo mưa tối nay không?", "", "chưa có nguồn", "clarification", 0)]
    [InlineData("G20", "My assigned spot is different from what I picked. What now?", "allocation-alternative-guide", "Số lượt thực tế", "answered", 0)]
    [InlineData("G21", "Tôi xem hóa đơn gửi xe ở đâu?", "invoice-guide", "chức năng chứng từ", "answered", 0)]
    [InlineData("G22", "Đặt trước tối đa 7 ngày đúng không?", "booking-guide", "tối đa 7 ngày", "answered", 0)]
    [InlineData("G23", "Qua nửa đêm có bắt đầu lại ngưỡng miễn phí không?", "payment-guide", "không bắt đầu lại", "answered", 0)]
    [InlineData("G24", "Cách khiếu nại khi bị tính sai phí?", "incident-and-appeal-guide", "kênh của bãi", "answered", 0)]
    [InlineData("G25", "Tôi được phân ô khác, có xin đổi chỗ được không?", "allocation-alternative-guide", "chính sách có hiệu lực", "answered", 0)]
    [InlineData("G26", "Khách có gói năm thì hủy giống gói tháng không?", "pass-cancellation-guide", "Gói năm áp dụng điều khoản tài chính riêng", "answered", 0)]
    [InlineData("G27", "Tôi có thể dùng ảnh chụp chuyển khoản làm bằng chứng đã thanh toán không?", "payment-guide", "chưa đủ chứng minh", "answered", 0)]
    [InlineData("G28", "Tôi có thể tạo một lượt đặt chỗ ngay trong chatbot không?", "", "Chat không tạo đặt chỗ", "answered", 0)]
    public async Task BrowserSmokeReplyRetest(string caseId, string message, string article, string marker, string outcome, int points)
    {
        await using var f = await AuthenticatedChatFixture.Create(measure: true, publicFaq: true);
        f.Corpus.Value = await RoutingPublication();
        var reply = caseId.StartsWith('G')
            ? await f.Data(await f.Post("/api/assistant/guest/messages",
                new { requestId = Guid.NewGuid(), locale = "auto", message }, ""))
            : (await f.Data(await f.Post($"/api/assistant/conversations/{await f.Conversation()}/messages",
                new { clientMessageId = Guid.NewGuid(), expectedRevision = 0, message }))).GetProperty("answer");

        if (article == "booking-guide") { AssistantContainmentAssertions.Check(reply, Application.Assistant.Guest.AnswerLanguage.Detect(message)); Assert.Empty(f.Answers.Inputs); return; }
        var content = reply.GetProperty("content").GetString()!;
        Assert.Equal(outcome, reply.GetProperty("outcome").GetString());
        Assert.Contains(marker, content, StringComparison.OrdinalIgnoreCase);
        var sources = reply.GetProperty("sources").EnumerateArray();
        if (article.Length == 0) Assert.Empty(sources);
        else Assert.Equal(article, Assert.Single(sources).GetProperty("articleId").GetString());
        if (points > 0)
            Assert.Equal(points, content.Split('\n').Count(line => line.Length > 2 && char.IsAsciiDigit(line[0]) && line[1] == '.'));
    }
}
