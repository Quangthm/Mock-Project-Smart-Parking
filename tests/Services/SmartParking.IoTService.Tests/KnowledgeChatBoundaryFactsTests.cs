using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using SmartParking.IoTService.Application.Assistant.Guest;
using SmartParking.IoTService.Application.Assistant.Knowledge;

namespace SmartParking.IoTService.Tests;

// SPARK-273 TJ Mục 4: "exactly at the deadline" facts beyond the refund tiers, only when the parser is sure and the
// published article states the boundary. Examples are written from the Knowledge wording, not from any holdout set.
public sealed class KnowledgeChatBoundaryFactsTests
{
    private static readonly PublicKnowledge Corpus = PartAFaqTests.Corpus();
    private static readonly MethodInfo ComputeMethod = typeof(KnowledgeChatRequest).Assembly
        .GetType("SmartParking.IoTService.Application.Assistant.Knowledge.KnowledgeChatBoundaryFacts", true)!
        .GetMethod("Compute", BindingFlags.Static | BindingFlags.NonPublic)!;

    [Theory]
    // Monthly pass activation: exactly at the deadline is late.
    [InlineData("Tiền gói tháng được xác minh đúng bằng hạn giữ thanh toán thì gói có được kích hoạt không?", "vi", "trễ")]
    [InlineData("If my monthly pass payment is recorded exactly at the deadline, is the pass activated?", "en", "is late")]
    [InlineData("goi thang ghi nhan dung luc het han thi co kich hoat khong", "vi", "trễ")]
    // Alternate space: accepting exactly at the deadline means expired.
    [InlineData("Tôi chấp nhận chỗ thay thế đúng lúc hết hạn hiển thị thì còn được không?", "vi", "hết hạn")]
    [InlineData("What if I accept the alternate space offer at the exact moment it expires?", "en", "expired")]
    [InlineData("Xác nhận chỗ thay thế đúng bằng hạn có được không?", "vi", "hết hạn")]
    // Arrival: exactly at the arrival deadline is on time (the opposite boundary).
    [InlineData("Bãi có bật dung sai đến trễ; nếu tôi có mặt ngay lúc hết hạn đến thì có bị tính vắng mặt không?", "vi", "đúng giờ")]
    [InlineData("With the late-arrival tolerance on, I arrive exactly when the grace period ends. Am I a no-show?", "en", "on time")]
    public void AnExactDeadlineQuestionGetsTheBoundaryFact(string question, string language, string expected)
    {
        var fact = Assert.Single(Compute(question, language, Corpus));
        Assert.Contains(expected, fact);
    }

    [Theory]
    // No explicit exact moment.
    [InlineData("Gói tháng được kích hoạt khi nào?", "vi")]
    [InlineData("How long do I have to accept an alternate space?", "en")]
    [InlineData("Đến trễ 10 phút thì sao?", "vi")]
    [InlineData("I will arrive before the deadline, is that fine?", "en")]
    // A clock time without a deadline word is not parsed.
    [InlineData("Gói tháng thanh toán lúc 8:00 thì kích hoạt chưa?", "vi")]
    // Yearly passes have their own terms.
    [InlineData("If my yearly pass payment is recorded exactly at the deadline, is it activated?", "en")]
    // An exact moment without a known topic.
    [InlineData("What happens exactly at the deadline?", "en")]
    // Review R4: "tôi/muốn" are not arrival words, "áp dụng hạn" / "hạn mức" are not a deadline moment, and a bare
    // "đúng hạn" means "in time".
    [InlineData("Tôi muốn biết nếu thanh toán đặt chỗ đúng lúc hết hạn giữ thì đơn có bị hủy không?", "vi")]
    [InlineData("toi muon huy dat cho dung han co duoc hoan 100% khong", "vi")]
    [InlineData("goi thang ap dung han giu thanh toan bao lau", "vi")]
    [InlineData("goi thang su dung han che gio khong, mua the nao", "vi")]
    [InlineData("Tôi đã gia hạn gói tháng đúng hạn nhưng chưa thấy kích hoạt", "vi")]
    [InlineData("Gói năm thanh toán đúng bằng hạn thì có kích hoạt không?", "vi")]
    // Refund tiers stay with KnowledgeChatPolicyFacts.
    [InlineData("Hủy đặt chỗ đúng hạn chót 15 phút trước giờ bắt đầu thì hoàn bao nhiêu?", "vi")]
    public void OtherQuestionsGetNoBoundaryFact(string question, string language) =>
        Assert.Empty(Compute(question, language, Corpus));

    [Fact]
    public void AnArticleWithoutTheBoundaryRuleGivesNoFact()
    {
        var articles = Corpus.Articles.Select(article => article.Id == "allocation-alternative-guide"
            ? article with { Vi = "Bãi có thể đề nghị một chỗ thay thế tương thích." } : article).ToArray();

        Assert.Empty(Compute("What if I accept the alternate space offer at the exact moment it expires?", "en",
            Corpus with { Articles = articles }));
    }

    [Fact]
    public void TheAlternateFactAloneWhenTheSentenceStartsWithToi()
    {
        var fact = Assert.Single(Compute("Tôi muốn chấp nhận chỗ thay thế đúng lúc hết hạn thì sao?", "vi", Corpus));
        Assert.Contains("hết hạn", fact);
    }

    [Fact]
    public void TwoTopicsInOneQuestionGetTwoFacts()
    {
        var facts = Compute("Nếu tôi chấp nhận chỗ thay thế đúng lúc hết hạn, rồi đến trễ ngay khi hết hạn đến, thì sao?", "vi", Corpus);

        Assert.Equal(2, facts.Count);
    }

    // SPARK-273 TK Mục 1a: tolerance off keeps the booking until its end time; no exact-moment wording is needed.
    [Theory]
    [InlineData("Nếu bãi tắt dung sai đến trễ thì tôi đến sau giờ bắt đầu 20 phút có còn chỗ không?", "vi", "còn đến giờ kết thúc")]
    [InlineData("Bãi không bật dung sai, tôi tới bãi trễ thì đặt chỗ còn hiệu lực không?", "vi", "không yêu cầu đến trước hoặc đúng giờ bắt đầu")]
    [InlineData("dung sai da tat thi den tre co bi tinh vang mat khong", "vi", "còn đến giờ kết thúc")]
    [InlineData("Nếu không có khoảng đệm thì đến trễ có bị coi là vắng mặt ngay không?", "vi", "chưa thể kết luận vắng mặt trước giờ kết thúc")]
    [InlineData("If the late-arrival tolerance is turned off and I arrive after the start time, is my booking still valid?", "en", "lasts until its end time")]
    [InlineData("The lot has no grace period. If I show up late, am I a no-show right away?", "en", "a no-show cannot be concluded before the end time")]
    [InlineData("With the tolerance disabled, do I have to arrive before the start time?", "en", "arriving before or at the start time is not required")]
    // Review R1: chained auxiliaries, "chưa bật", "tính năng", a zero tolerance.
    [InlineData("Dung sai đến trễ đã bị tắt, tôi tới bãi sau giờ bắt đầu thì sao?", "vi", "còn đến giờ kết thúc")]
    [InlineData("Bãi chưa bật dung sai thì đến trễ có mất chỗ không?", "vi", "còn đến giờ kết thúc")]
    [InlineData("Nếu bãi tắt tính năng dung sai thì tôi đến trễ được không?", "vi", "còn đến giờ kết thúc")]
    [InlineData("Dung sai bằng 0 thì đến sau giờ bắt đầu có bị tính vắng mặt không?", "vi", "còn đến giờ kết thúc")]
    // With the tolerance off, an exact-deadline arrival question gets the end-time fact only.
    [InlineData("Bãi tắt dung sai, tôi đến bãi đúng lúc hết hạn thì có bị tính vắng mặt không?", "vi", "còn đến giờ kết thúc")]
    public void ToleranceOffGetsTheEndTimeFact(string question, string language, string expected)
    {
        var fact = Assert.Single(Compute(question, language, Corpus));
        Assert.Contains(expected, fact);
    }

    [Theory]
    // Tolerance on, or not mentioned.
    [InlineData("Dung sai đến trễ mặc định là bao nhiêu phút?", "vi")]
    [InlineData("With the late-arrival tolerance on, how late can I arrive?", "en")]
    // "Grace" and "khoảng đệm" without an arrival word are about other rules (the free parking threshold).
    [InlineData("Is there no grace period for the parking fee at checkout?", "en")]
    [InlineData("Bỏ khoảng đệm thì phí gửi xe tính thế nào?", "vi")]
    // Other switches.
    [InlineData("Tôi tắt thông báo thì có bị tính vắng mặt không?", "vi")]
    // Review R1: "tóm tắt" is not "tắt"; leaving late is an overstay question.
    [InlineData("Tóm tắt dung sai đến trễ giúp tôi", "vi")]
    [InlineData("If there is no grace period, will I be charged extra for leaving late?", "en")]
    public void OtherToleranceQuestionsGetNoEndTimeFact(string question, string language) =>
        Assert.Empty(Compute(question, language, Corpus));

    [Fact]
    public void AnArrivalArticleWithoutTheToleranceOffRuleGivesNoEndTimeFact()
    {
        var articles = Corpus.Articles.Select(article => article.Id == "arrival-and-no-show-guide"
            ? article with { Vi = "Nếu đến sau giờ bắt đầu, hãy xem hạn đến và trạng thái trong chi tiết đặt chỗ." } : article).ToArray();

        Assert.Empty(Compute("Nếu bãi tắt dung sai đến trễ thì sao?", "vi", Corpus with { Articles = articles }));
    }

    [Fact]
    public void ThePromptKeepsTheBookingUntilItsEndTimeWhenToleranceIsOff()
    {
        var instructions = (string)typeof(KnowledgeChatRequest).Assembly
            .GetType("SmartParking.IoTService.Application.Assistant.Navigation.AssistantPromptResources", true)!
            .GetProperty("Instructions", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
        Assert.Contains("When late-arrival tolerance is off, the booking's entitlement lasts until its end time; never require arriving by the start time.",
            instructions);
    }

    [Theory]
    [InlineData("guest")]
    [InlineData("driver")]
    public async Task TheBoundaryFactIsSentToTheModelAsAComputedFact(string role)
    {
        var bodies = new ConcurrentQueue<string>();
        using var transport = new KnowledgeChatProviderTransport(async (request, ct) =>
        {
            bodies.Enqueue(await request.Content!.ReadAsStringAsync(ct));
            var text = JsonSerializer.Serialize(new
            {
                kind = "answer", reply = "Accepting exactly at the deadline means the offer has expired.",
                sourceIds = new[] { "allocation-alternative-guide" }
            });
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new
                {
                    candidates = new[] { new { finishReason = "STOP", content = new { role = "model", parts = new[] { new { text } } } } }
                })
            };
        });
        await using var host = await KnowledgeChatPipelineHost.Start(role, transport,
            llm: new FaqLlmOptions { RetryDelay = TimeSpan.FromMilliseconds(20) });
        const string question = "What if I accept the alternate space offer at the exact moment it expires?";

        if (role == "guest") await KnowledgeChatPipelineHost.Data(await host.PostGuest(question));
        else await KnowledgeChatPipelineHost.Data(await host.PostChat(await host.OpenConversation(), question, 0));

        using var wire = JsonDocument.Parse(Assert.Single(bodies));
        using var input = JsonDocument.Parse(wire.RootElement.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString()!);
        var fact = Assert.Single(input.RootElement.GetProperty("computedFacts").EnumerateArray()).GetString();
        Assert.Contains("accepting exactly at the deadline means the offer has expired", fact);
    }

    [Theory]
    [InlineData("guest", "Nếu bãi tắt dung sai đến trễ thì tôi đến sau giờ bắt đầu có bị tính vắng mặt không?", "còn đến giờ kết thúc")]
    [InlineData("driver", "If the late-arrival tolerance is off, can I still arrive after the start time?", "lasts until its end time")]
    public async Task TheToleranceOffFactIsSentToTheModel(string role, string question, string expected)
    {
        var bodies = new ConcurrentQueue<string>();
        using var transport = new KnowledgeChatProviderTransport(async (request, ct) =>
        {
            bodies.Enqueue(await request.Content!.ReadAsStringAsync(ct));
            var text = JsonSerializer.Serialize(new
            {
                kind = "answer", reply = role == "guest" ? "Đặt chỗ còn hiệu lực đến giờ kết thúc." : "The booking lasts until its end time.",
                sourceIds = new[] { "arrival-and-no-show-guide" }
            });
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new
                {
                    candidates = new[] { new { finishReason = "STOP", content = new { role = "model", parts = new[] { new { text } } } } }
                })
            };
        });
        await using var host = await KnowledgeChatPipelineHost.Start(role, transport,
            llm: new FaqLlmOptions { RetryDelay = TimeSpan.FromMilliseconds(20) });

        if (role == "guest") await KnowledgeChatPipelineHost.Data(await host.PostGuest(question));
        else await KnowledgeChatPipelineHost.Data(await host.PostChat(await host.OpenConversation(), question, 0));

        using var wire = JsonDocument.Parse(Assert.Single(bodies));
        using var input = JsonDocument.Parse(wire.RootElement.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString()!);
        var fact = Assert.Single(input.RootElement.GetProperty("computedFacts").EnumerateArray()).GetString();
        Assert.Contains(expected, fact);
    }

    private static IReadOnlyList<string> Compute(string question, string language, PublicKnowledge knowledge) =>
        (IReadOnlyList<string>)ComputeMethod.Invoke(null, [question, language, knowledge])!;
}
