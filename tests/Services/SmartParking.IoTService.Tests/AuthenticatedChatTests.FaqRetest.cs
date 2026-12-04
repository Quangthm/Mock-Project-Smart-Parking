namespace SmartParking.IoTService.Tests;

public sealed partial class AuthenticatedChatTests
{
    [Theory]
    [InlineData("Đổi sang ô tô sau khi chọn bãi cho xe máy thì cần kiểm tra gì?", "booking-guide", "cần kiểm tra lại bãi/khu vực tương thích")]
    [InlineData("Tôi lỡ trả hai lần cho cùng một đặt chỗ, xử lý thế nào?", "incident-and-appeal-guide", "kênh của bãi")]
    [InlineData("I paid twice for the same booking. What should I do?", "incident-and-appeal-guide", "kênh của bãi")]
    [InlineData("Phí lúc ra cao hơn giá tôi đã thấy, gửi phản ánh ở đâu?", "incident-and-appeal-guide", "không đồng nghĩa đã chấp nhận")]
    [InlineData("How do I get a parking invoice?", "invoice-guide", "nếu chức năng đó đang được cung cấp")]
    [InlineData("My assigned spot is different from what I picked. What now?", "allocation-alternative-guide", "Số lượt thực tế theo chính sách có hiệu lực")]
    [InlineData("Tôi hủy lịch đặt trước giờ bắt đầu 20 phút thì sao?", "cancellation-refund-guide", "15 phút đến dưới 30 phút")]
    [InlineData("Đặt trước tối đa 7 ngày đúng không?", "booking-guide", "không phải giới hạn cố định cho mọi bãi")]
    [InlineData("How early can I reserve parking?", "booking-guide", "up to 7 days in advance")]
    [InlineData("Gửi qua nửa đêm có cộng lại 15 phút miễn phí không?", "payment-guide", "Qua nửa đêm không bắt đầu lại ngưỡng miễn phí")]
    [InlineData("Đỗ qua nửa đêm có bắt đầu lại ngưỡng miễn phí không?", "payment-guide", "Qua nửa đêm không bắt đầu lại ngưỡng miễn phí")]
    [InlineData("Đỗ xe quá giờ", "payment-guide", "có thể phát sinh phí")]
    [InlineData("Hệ thống không tải được lịch đặt thì tôi nên làm gì?", "troubleshooting-guide", "không thể kết luận")]
    [InlineData("Đến bãi rồi nhưng mã QR không quét được thì làm gì?", "walk-in-and-entry-guide", "nhờ Operator kiểm tra")]
    public async Task FocusedFaqReturnsTheSamePublishedGuidanceForGuestAndDriver(string message, string article, string condition)
    {
        var owner = new AuthenticatedChatReadOwner();
        await using var f = await AuthenticatedChatFixture.Create(owner: owner, measure: true, publicFaq: true);
        f.Corpus.Value = await RoutingPublication();

        var guest = await f.Data(await f.Post("/api/assistant/guest/messages",
            new { requestId = Guid.NewGuid(), locale = "auto", message }, ""));
        var chat = await f.Data(await f.Post($"/api/assistant/conversations/{await f.Conversation()}/messages",
            new { clientMessageId = Guid.NewGuid(), expectedRevision = 0, message }));

        foreach (var reply in new[] { guest, chat.GetProperty("answer") })
        {
            if (article == "booking-guide") { AssistantContainmentAssertions.Check(reply, Application.Assistant.Guest.AnswerLanguage.Detect(message)); continue; }
            Assert.Equal("knowledge", reply.GetProperty("mode").GetString());
            Assert.Equal("answered", reply.GetProperty("outcome").GetString());
            Assert.Contains(condition, reply.GetProperty("content").GetString());
            Assert.Equal(article, Assert.Single(reply.GetProperty("sources").EnumerateArray()).GetProperty("articleId").GetString());
            Assert.Empty(reply.GetProperty("cards").EnumerateArray());
        }
        Assert.Empty(owner.Paths);
    }

    [Theory]
    [InlineData("Tôi xem lịch đặt sắp tới ở đâu trên SmartParking?")]
    [InlineData("How can I see my upcoming reservations?")]
    public async Task UpcomingReservationNavigationDoesNotReadOrDispatch(string message)
    {
        var owner = new AuthenticatedChatReadOwner();
        await using var f = await AuthenticatedChatFixture.Create(owner: owner);
        f.Corpus.Value = await RoutingPublication();
        f.EnableProvider();
        var response = await f.Data(await f.Post($"/api/assistant/conversations/{await f.Conversation()}/messages",
            new { clientMessageId = Guid.NewGuid(), expectedRevision = 0, message }));

        var reply = response.GetProperty("answer");
        Assert.Equal("answered", reply.GetProperty("outcome").GetString());
        Assert.Equal("system", reply.GetProperty("mode").GetString());
        Assert.Contains("Current booking", reply.GetProperty("content").GetString());
        Assert.Empty(owner.Paths);
        Assert.Empty(f.Answers.Inputs);
    }

    [Theory]
    [InlineData("How do I obtain a hotel invoice?")]
    [InlineData("How far ahead of time can I book an airline ticket by default?")]
    [InlineData("The fee was the wrong amount for coffee, how can I report it?")]
    [InlineData("This QR code won't scan at the entry gate to the aquarium, what should I do?")]
    [InlineData("My concert spot differs from the one I chose. What now?")]
    public async Task FocusedFaqDoesNotDispatchUnrelatedTopics(string message)
    {
        await using var f = await AuthenticatedChatFixture.Create(publicFaq: true);
        f.Corpus.Value = await RoutingPublication();
        f.EnableProvider();

        var reply = await f.Data(await f.Post("/api/assistant/guest/messages",
            new { requestId = Guid.NewGuid(), locale = "auto", message }, ""));

        Assert.Equal("clarification", reply.GetProperty("outcome").GetString());
        Assert.Empty(reply.GetProperty("sources").EnumerateArray());
        Assert.Empty(f.Answers.Inputs);
    }
}
