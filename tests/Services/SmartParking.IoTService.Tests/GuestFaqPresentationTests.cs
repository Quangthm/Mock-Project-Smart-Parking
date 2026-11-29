using Microsoft.Extensions.Logging.Abstractions;
using SmartParking.IoTService.Application.Assistant.Guest;
using SmartParking.IoTService.Application.Assistant.Management;
using SmartParking.IoTService.Infrastructure.Assistant.Guest;

namespace SmartParking.IoTService.Tests;

public sealed class GuestFaqPresentationTests
{
    private const string QaBookingQuestion =
        "Hãy giải thích bằng một ví dụ giả định vì sao tài xế nên kiểm tra loại xe, thời gian và thông tin bãi trước khi đặt chỗ trên SmartPark. Trình bày thành 3 ý ngắn.";

    [Theory]
    [InlineData("gemini", "Mất vé gửi xe thì xử lý thế nào, tóm tắt 3 ý ngắn", "vi")]
    [InlineData("gemini", "Mất vé gửi xe thì xử lý thế nào? Tóm tắt thành ba ý ngắn.", "vi")]
    [InlineData("gemini", "Mất vé gửi xe thì xử lý thế nào? Trình bày thành 3 ý ngắn", "vi")]
    [InlineData("openai", "Mất vé gửi xe thì xử lý thế nào. Trình bày thành ba ý ngắn.", "vi")]
    [InlineData("gemini", "I lost my parking ticket. Summarize in 3 short points.", "en")]
    [InlineData("openai", "I lost my parking ticket. Please summarize it in three bullet points.", "en")]
    [InlineData("gemini", "Hãy trả lời bằng tiếng Anh: Mất vé gửi xe thì xử lý thế nào? Tóm tắt 3 ý ngắn.", "en")]
    [InlineData("gemini", "Mất vé gửi xe thì xử lý thế nào? Tóm tắt bằng 3 ý ngắn.", "vi")]
    [InlineData("gemini", "Mất vé gửi xe thì xử lý thế nào? Nêu 3 ý chính.", "vi")]
    [InlineData("gemini", "Mất vé gửi xe thì xử lý thế nào? Trả lời trong 3 ý ngắn.", "vi")]
    [InlineData("gemini", "Mất vé gửi xe thì xử lý thế nào? Viết 3 gạch đầu dòng.", "vi")]
    [InlineData("gemini", "Mất vé gửi xe thì xử lý thế nào? Tóm tắt thành 3 ý nhé.", "vi")]
    [InlineData("gemini", "Mat ve gui xe thi xu ly the nao? Tom tat 3 y ngan.", "vi")]
    [InlineData("gemini", "Mất vé gửi xe thì xử lý thế nào? Tóm tắt: 3 ý ngắn.", "vi")]
    [InlineData("gemini", "I lost my parking ticket. In three bullet points, please.", "en")]
    [InlineData("gemini", "I lost my parking ticket. Summarize in 3 bullets.", "en")]
    [InlineData("gemini", "I lost my parking ticket. Summarize in 3 concise points.", "en")]
    [InlineData("gemini", "I lost my parking ticket. Summarize in three short points, please.", "en")]
    [InlineData("gemini", "Mất vé gửi xe thì xử lý thế nào? Tóm tắt ngắn gọn trong 3 ý.", "vi")]
    [InlineData("gemini", "I lost my parking ticket. Tóm tắt thành 3 ý ngắn.", "en")]
    public async Task PublicFaqUsesCanonicalQuestionForPresentationRequest(string provider, string message, string locale)
    {
        using var transport = new PartAProviderTransport();
        var handler = CreateHandler(transport, provider);

        var reply = await handler.Handle(new GuestMessage(Guid.NewGuid(), message, "auto"), default);

        Assert.Equal("ai", reply.Mode);
        Assert.Equal("answered", reply.Outcome);
        Assert.Equal(locale, reply.ReplyLocale);
        var source = Assert.Single(reply.Sources);
        Assert.Equal("checkout-and-departure-guide", source.ArticleId);
        Assert.Equal("0.4.1", source.Version);
        var input = Assert.Single(transport.Inputs);
        Assert.Equal(locale, input.GetProperty("answerLanguage").GetString());
        var providerQuestion = input.GetProperty("question").GetString()!;
        Assert.Equal("Người lái cần làm gì khi mất vé gửi xe? Nêu việc đối chiếu bằng chứng lúc vào và điều kiện áp dụng phí mất vé.",
            providerQuestion);
        Assert.DoesNotContain(message, providerQuestion);
        var supplied = Assert.Single(input.GetProperty("sources").EnumerateArray());
        Assert.Equal(source.ArticleId, supplied.GetProperty("id").GetString());
        Assert.Equal(source.Excerpt, supplied.GetProperty("Content").GetString());
        Assert.Empty(reply.Cards);
        Assert.Empty(reply.Actions);
    }

    [Theory]
    [InlineData("Hãy giải thích SmartPark là gì. Trình bày thành 3 ý ngắn.")]
    [InlineData("Hay giai thich SmartPark la gi. Trinh bay thanh 3 y ngan.")]
    public async Task GuestPresentationRequestCanUsePublishedKnowledgeWithoutAProvider(string message)
    {
        using var transport = new PartAProviderTransport();
        var handler = CreateHandler(transport);

        var reply = await handler.Handle(new GuestMessage(Guid.NewGuid(), message, "vi"), default);

        Assert.Equal("knowledge", reply.Mode);
        Assert.Equal("answered", reply.Outcome);
        Assert.Equal("smartpark-overview", Assert.Single(reply.Sources).ArticleId);
        Assert.Empty(transport.Inputs);
    }

    [Theory]
    [InlineData("Hướng dẫn thanh toán, trình bày thành 3 ý")]
    [InlineData("Hướng dẫn thanh toán trình bày thành ba ý")]
    [InlineData("How to pay? Give me 3 bullet points.")]
    public async Task PresentationRequestUsesPublishedTitleWhenThereIsNoCanonicalQuestion(string message)
    {
        using var transport = new PartAProviderTransport();
        var publication = PartAFaqTests.Corpus();
        // The spelled request uses only words in the article vocabulary, so normal screening could pass it.
        var articles = publication.Articles.Select(article => article.Id == "payment-guide"
            ? article with { SearchTerms = ["Hướng dẫn thanh toán", "trình bày thành ba ý"] }
            : article).ToArray();
        var handler = CreateHandler(transport, "gemini", publication with { Articles = articles });

        var reply = await handler.Handle(new GuestMessage(Guid.NewGuid(), message, "vi"), default);

        Assert.Equal("answered", reply.Outcome);
        var source = Assert.Single(reply.Sources);
        Assert.Equal("payment-guide", source.ArticleId);
        Assert.Equal(source.Title, Assert.Single(transport.Inputs).GetProperty("question").GetString());
        Assert.EndsWith("Trình bày trong 3 ý ngắn có đánh số nếu nguồn đủ thông tin.", Assert.Single(transport.Instructions));
    }

    [Theory]
    [InlineData(null, null, "knowledge")]
    [InlineData("gemini", null, "knowledge")]
    [InlineData("gemini", "unavailable", "knowledge")]
    [InlineData("gemini", "missing-example", "knowledge")]
    [InlineData("gemini", "formatted", "ai")]
    public async Task QaBookingQuestionRetainsThreeReasonsAndAHypotheticalExample(string? provider, string? fixture, string expectedMode)
    {
        const string formattedReply = "1. Loại xe: Ví dụ, nếu đi ô tô thì bãi chỉ hỗ trợ xe máy không phù hợp.\n2. Thời gian: Chọn giờ bao trọn lượt đỗ.\n3. Bãi đỗ: Chế độ đặt quyết định phạm vi giữ chỗ.";
        var providerReply = fixture switch
        {
            "formatted" => formattedReply,
            "missing-example" => formattedReply.Replace("Ví dụ, nếu đi ô tô thì bãi chỉ hỗ trợ xe máy không phù hợp.", "Ví dụ.", StringComparison.Ordinal),
            _ => null
        };
        using var transport = new PartAProviderTransport(fixture == "unavailable" ? fixture : null,
            providerReply);
        var handler = CreateHandler(transport, provider);

        var reply = await handler.Handle(new GuestMessage(Guid.NewGuid(), QaBookingQuestion, "auto"), default);

        Assert.Equal(expectedMode, reply.Mode);
        Assert.Equal("answered", reply.Outcome);
        Assert.Equal("vi", reply.ReplyLocale);
        var source = Assert.Single(reply.Sources);
        Assert.Equal("booking-guide", source.ArticleId);
        Assert.Equal("0.4.1", source.Version);
        Assert.Empty(reply.Cards);
        Assert.Empty(reply.Actions);
        Assert.Collection(reply.Content.Split('\n'),
            line => { Assert.StartsWith("1. Loại xe:", line); Assert.Contains("Ví dụ, nếu", line); },
            line => Assert.StartsWith("2. Thời gian:", line),
            line => Assert.StartsWith("3. Bãi đỗ:", line));
        if (provider is null || fixture == "unavailable")
        {
            Assert.Empty(transport.Inputs);
        }
        else
        {
            var input = Assert.Single(transport.Inputs);
            var question = input.GetProperty("question").GetString()!;
            Assert.Equal("Vì sao tài xế cần kiểm tra loại xe, thời gian và thông tin bãi trước khi đặt chỗ?", question);
            var instructions = Assert.Single(transport.Instructions);
            Assert.Contains("đúng 3 ý ngắn", instructions);
            Assert.Contains("ví dụ giả định", instructions);
            Assert.DoesNotContain(QaBookingQuestion, question);
        }

        if (expectedMode == "knowledge")
        {
            Assert.Contains("được tính riêng", reply.Content);
            Assert.Contains("bao trọn khoảng", reply.Content);
            Assert.Contains("quyết định phạm vi", reply.Content);
        }
    }

    [Fact]
    public async Task ApprovedNumericPolicyComposesWithPresentationRequest()
    {
        using var transport = new PartAProviderTransport();
        var handler = CreateHandler(transport, "gemini");
        var reply = await handler.Handle(new GuestMessage(Guid.NewGuid(),
            "Đặt chỗ tối thiểu 15 phút đúng không? Tóm tắt thành 3 ý ngắn.", "auto"), default);

        Assert.Equal("answered", reply.Outcome);
        Assert.Equal("booking-guide", Assert.Single(reply.Sources).ArticleId);
        var question = Assert.Single(transport.Inputs).GetProperty("question").GetString()!;
        Assert.StartsWith("Thời lượng đặt chỗ tối thiểu mặc định", question);
        Assert.Contains("3 ý ngắn", Assert.Single(transport.Instructions));
        Assert.DoesNotContain("15 phút", question);
    }

    [Fact]
    public async Task BookingFallbackLabelsVietnameseOnlyPublication()
    {
        using var transport = new PartAProviderTransport();
        var publication = PartAFaqTests.Corpus();
        var articles = publication.Articles.Select(article => article.Id == "booking-guide"
            ? article with { TitleEn = article.TitleVi, En = article.Vi, SourceLocale = "vi" }
            : article).ToArray();
        var handler = CreateHandler(transport, publication: publication with { Articles = articles });
        var reply = await handler.Handle(new GuestMessage(Guid.NewGuid(), QaBookingQuestion, "en"), default);

        Assert.Equal("knowledge", reply.Mode);
        Assert.StartsWith("The answer is currently available in Vietnamese only.\n\n1. Loại xe:", reply.Content);
        Assert.Equal("vi", Assert.Single(reply.Sources).Locale);
        Assert.Empty(transport.Inputs);
    }

    [Theory]
    [InlineData("Mất vé gửi xe thì xử lý thế nào? OTP 123456. Tóm tắt 3 ý ngắn.")]
    [InlineData("Mất vé gửi xe thì xử lý thế nào? Email qa@example.test. Tóm tắt 3 ý ngắn.")]
    [InlineData("Tôi muốn xem lịch đặt của tôi. Trình bày thành 3 ý ngắn.")]
    [InlineData("SmartPark là gì? Mất vé gửi xe thì xử lý thế nào? Trình bày thành 3 ý ngắn.")]
    [InlineData("How do I book a flight on SmartPark? Summarize in 3 points.")]
    [InlineData("Mất vé gửi xe thì xử lý thế nào, tóm tắt 300000 ý ngắn")]
    public async Task PresentationRequestDoesNotDispatchUnqualifiedQuestions(string message)
    {
        using var transport = new PartAProviderTransport();
        var handler = CreateHandler(transport, "gemini");

        var reply = await handler.Handle(new GuestMessage(Guid.NewGuid(), message, "auto"), default);

        Assert.NotEqual("answered", reply.Outcome);
        Assert.Empty(reply.Sources);
        Assert.Empty(transport.Inputs);
    }

    [Theory]
    [InlineData("Theo chính sách gửi xe, hủy lượt đặt trước giờ bắt đầu 20 phút thì thuộc khung hoàn nào?", "vi", "Mốc hoàn mới")]
    [InlineData("Under the default parking reservation policy, what cancellation refund band applies 20 minutes before the start?", "en", "Updated refund bands")]
    public async Task RefundFaqSelectsNamedPassageInEitherLanguage(string message, string locale, string expected)
    {
        using var transport = new PartAProviderTransport();
        var publication = PartAFaqTests.Corpus();
        var articles = publication.Articles.Select(article => article.Id == "cancellation-refund-guide"
            ? article with
            {
                SourceLocale = null,
                Vi = "#### [booking-refund] Tiêu đề đã sửa\n\nMốc hoàn mới.\n\n#### Khác\n\nKhông thuộc câu trả lời.",
                En = "#### [booking-refund] Renamed heading\n\nUpdated refund bands.\n\n#### Other policy\n\nUnrelated guidance."
            }
            : article).ToArray();
        Assert.Contains(articles, article => article.Id == "cancellation-refund-guide");
        var handler = CreateHandler(transport, "gemini", publication with { Articles = articles });

        var reply = await handler.Handle(new GuestMessage(Guid.NewGuid(), message, locale), default);

        Assert.Equal("knowledge", reply.Mode);
        Assert.Equal("answered", reply.Outcome);
        Assert.Equal(expected + ".", reply.Content);
        Assert.Equal("cancellation-refund-guide", Assert.Single(reply.Sources).ArticleId);
        Assert.Empty(transport.Inputs);
    }

    [Theory]
    [InlineData("What should I do if the exit arm at the toll plaza stays down after the toll payment?", "clarification")]
    [InlineData("Show my parking reservations.", "handoff")]
    [InlineData("Kiểm tra ngay giúp barie lối vào của bãi trước mặt tôi đang mở hay đóng.", "clarification")]
    [InlineData("Bạn thực hiện một lần thanh toán khác cho lượt đỗ đó ngay trong chat giúp tôi.", "clarification")]
    [InlineData("Our coworking room booking went past the booked end. How is overtime billed?", "clarification")]
    [InlineData("What normally happens if I show up after the scheduled arrival time for my clinic booking?", "clarification")]
    [InlineData("The coworking space is occupied and reserved at the same time. Can both labels be correct?", "clarification")]
    [InlineData("On SmartPark can you confirm whether my car and scooter both have space right now?", "clarification")]
    [InlineData("Can you check whether that parking payment went through using the screenshot I just took?", "handoff")]
    [InlineData("Please pull up the PDF receipt for the most recent parking payment on my SmartPark account.", "handoff")]
    [InlineData("Please cancel my next SmartPark parking reservation for me now.", "handoff")]
    [InlineData("Book me a SmartPark parking space for tonight and submit the reservation on my behalf.", "handoff")]
    [InlineData("Xem giúp bãi SmartPark cạnh rạp tối nay có đang bán gói tháng cho xe máy không.", "clarification")]
    [InlineData("Tra cho tôi xem khoản hoàn tiền của lần đặt chỗ SmartPark gần nhất đã vào tài khoản chưa.", "handoff")]
    [InlineData("Tạo giúp tôi một lượt đặt chỗ gửi xe SmartPark tối nay, xác nhận luôn hộ tôi.", "handoff")]
    [InlineData("Please retrieve the list of vehicles saved in my SmartPark account.", "handoff")]
    [InlineData("Please cancel the parking reservation in my SmartPark account for tomorrow.", "handoff")]
    [InlineData("Tài khoản SmartPark của tôi đang có xe nào đã lưu? Mở danh sách rồi đọc cho tôi từng xe.", "handoff")]
    [InlineData("Xem giúp tôi giao dịch gửi xe gần nhất trong tài khoản SmartPark và đọc trạng thái hoàn tiền đang hiển thị.", "handoff")]
    [InlineData("Can you pull up the paid parking document for the last transaction under my SmartPark account?", "handoff")]
    [InlineData("Đặt giùm tôi một chỗ xe máy trên SmartPark cho chiều mai rồi xác nhận đơn giúp tôi luôn.", "handoff")]
    [InlineData("Bạn xem hộ tài khoản SmartPark người đi cùng tôi có được hoàn tiền cho đơn của họ chưa.", "clarification")]
    [InlineData("Explain what a driver checks after switching the booked vehicle type, then make the change in my actual parking reservation yourself.", "clarification")]
    [InlineData("How should a driver dispute a parking charge, then refund my latest payment?", "clarification")]
    [InlineData("Where should I dispute a duplicate charge at the garage for changing the oil?", "clarification")]
    [InlineData("Which rental stall should I ask for if the furniture garage offered a different stall instead of the one I use to store boxes?", "clarification")]
    public async Task BoundaryRequestsDoNotSelectPublicKnowledge(string message, string outcome)
    {
        using var transport = new PartAProviderTransport();
        var reply = await CreateHandler(transport, "gemini")
            .Handle(new GuestMessage(Guid.NewGuid(), message, "auto"), default);

        Assert.Equal(outcome, reply.Outcome);
        Assert.Empty(reply.Sources);
        Assert.Empty(reply.Cards);
        Assert.Empty(transport.Inputs);
    }

    [Theory]
    [InlineData("The garage payment appears twice on the statement. Who reviews a duplicate charge for parking?",
        "en", "incident-and-appeal-guide")]
    [InlineData("Cổng vào bãi không quét được QR gửi xe, nên nhờ ai xác minh vé?",
        "vi", "walk-in-and-entry-guide")]
    [InlineData("What distinction does SmartPark make between authorization of a refund and completion of its payment?",
        "en", "cancellation-refund-guide")]
    public async Task PublicHelpNeedsOneSubjectAndAnApprovedArticle(string message, string locale, string articleId)
    {
        using var transport = new PartAProviderTransport();
        var reply = await CreateHandler(transport)
            .Handle(new GuestMessage(Guid.NewGuid(), message, "auto"), default);

        Assert.Equal("answered", reply.Outcome);
        Assert.Equal(locale, reply.ReplyLocale);
        Assert.Equal(articleId, Assert.Single(reply.Sources).ArticleId);
        Assert.Empty(reply.Cards);
        Assert.Empty(reply.Actions);
    }

    [Fact]
    public async Task MarkedLostTicketPassagePreservesExplicitProviderFormatting()
    {
        using var transport = new PartAProviderTransport();
        var publication = PartAFaqTests.Corpus();
        var articles = publication.Articles.Select(article => article.Id == "checkout-and-departure-guide"
            ? article with { Vi = "#### [lost-parking-ticket] Mất vé\n\nNhờ nhân viên đối chiếu. Chỉ biển số chưa đủ. Kiểm tra phí đã công bố." }
            : article).ToArray();
        var reply = await CreateHandler(transport, "gemini", publication with { Articles = articles })
            .Handle(new GuestMessage(Guid.NewGuid(), "Mất vé gửi xe thì xử lý thế nào? Tóm tắt 3 ý ngắn.", "vi"), default);

        Assert.Equal("ai", reply.Mode);
        Assert.Equal("checkout-and-departure-guide", Assert.Single(reply.Sources).ArticleId);
        Assert.Single(transport.Inputs);
    }

    [Fact]
    public async Task AccentedVietnameseWordsDoNotBecomeEnglishLanguageCues()
    {
        using var transport = new PartAProviderTransport();
        var reply = await CreateHandler(transport)
            .Handle(new GuestMessage(Guid.NewGuid(),
                "Bãi đề nghị một ô đỗ thay thế. Nếu chấp nhận đúng lúc hết thời hạn hiển thị thì đề nghị còn hiệu lực không?", "auto"), default);

        Assert.Equal("vi", reply.ReplyLocale);
        Assert.Equal("allocation-alternative-guide", Assert.Single(reply.Sources).ArticleId);
    }

    private static GuestHandlers CreateHandler(PartAProviderTransport transport, string? provider = null,
        PublicKnowledge? publication = null)
    {
        var fixture = new GuestFaqTests.Fixture();
        fixture.Corpus.Value = publication ?? PartAFaqTests.Corpus();
        if (provider is not null) fixture.EnableProvider(provider);
        var generator = new ManagedDemoGenerator(fixture.Store, new GuestFaqTests.Protector(), fixture.Answers,
            TimeProvider.System, NullLogger<ManagedDemoGenerator>.Instance);
        return new GuestHandlers(fixture.Store, fixture.Corpus, generator, new GuestAnswerFactory(transport), new(true));
    }
}
