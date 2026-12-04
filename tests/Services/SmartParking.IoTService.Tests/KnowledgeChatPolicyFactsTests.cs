using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using SmartParking.IoTService.Application.Assistant.Guest;
using SmartParking.IoTService.Application.Assistant.Knowledge;
using static SmartParking.IoTService.Tests.KnowledgeChatPipelineHost;

namespace SmartParking.IoTService.Tests;

// SPARK-273 TI: the refund tier of each stated cancellation lead time is computed from the published table, sent to
// the model as computedFacts and checked against the reply.
public sealed class KnowledgeChatPolicyFactsTests
{
    private const string TraceCategory = "SmartParking.IoTService.Application.Assistant.Knowledge.FaqRequestTrace";
    private static readonly PublicKnowledge Corpus = PartAFaqTests.Corpus();
    private static readonly Type PolicyFacts = typeof(KnowledgeChatRequest).Assembly
        .GetType("SmartParking.IoTService.Application.Assistant.Knowledge.KnowledgeChatPolicyFacts", true)!;
    private static readonly Type FactType = typeof(KnowledgeChatRequest).Assembly
        .GetType("SmartParking.IoTService.Application.Assistant.Knowledge.RefundTierFact", true)!;

    [Fact]
    public void TheTierTableIsReadFromThePublishedKnowledge()
    {
        var table = Invoke("Table", Corpus)!;

        Assert.Equal((30, 15, 100, 50, 0), (Int(table, "Full"), Int(table, "Partial"), Int(table, "FullRate"),
            Int(table, "PartialRate"), Int(table, "LateRate")));
    }

    [Fact]
    public void KnowledgeWithoutATierTableGivesNoFacts()
    {
        var article = Corpus.Articles[0] with { Vi = "Hủy theo điều khoản đã chấp nhận.", En = "" };
        var knowledge = Corpus with { Articles = [article] };

        Assert.Empty(Compute("Hủy trước 20 phút được hoàn bao nhiêu?", null, "vi", knowledge));
    }

    [Theory]
    [InlineData("Nếu tôi hủy lịch đặt chỗ trước giờ bắt đầu 0 phút thì được hoàn bao nhiêu?", "vi", 0, 0)]
    [InlineData("Hủy đặt chỗ trước 14 phút thì hoàn mấy phần trăm?", "vi", 14, 0)]
    [InlineData("Tôi hủy lịch đúng 15 phút trước giờ bắt đầu thì sao?", "vi", 15, 50)]
    [InlineData("huy dat cho truoc 20 phut duoc hoan bao nhieu", "vi", 20, 50)]
    [InlineData("If I cancel my reservation 29 minutes before the start, how much comes back?", "en", 29, 50)]
    [InlineData("Hủy trước nửa tiếng có được hoàn đủ không?", "vi", 30, 100)]
    [InlineData("Cancelling a booking 40 minutes ahead, what is refunded?", "en", 40, 100)]
    [InlineData("Hủy booking trước 1 tiếng thì được hoàn bao nhiêu?", "vi", 60, 100)]
    [InlineData("toi huy cho con 15p nua la toi gio vao thi duoc hoan khong", "vi", 15, 50)]
    // A quarter of an hour is 15 minutes, not "an hour".
    [InlineData("If I call off my parking spot a quarter of an hour before it begins, what share comes back?", "en", 15, 50)]
    [InlineData("The customer cancelled the booking three quarters of an hour early. Refund?", "en", 45, 100)]
    [InlineData("I cancel the reservation twelve minutes before the start. What do I get back?", "en", 12, 0)]
    [InlineData("A driver withdraws twenty-five minutes before arrival, how much is refunded?", "en", 25, 50)]
    [InlineData("Hủy chỗ trước mười lăm phút thì nhận lại bao nhiêu?", "vi", 15, 50)]
    [InlineData("Hủy lịch trước hai mươi lăm phút thì nhận lại bao nhiêu?", "vi", 25, 50)]
    [InlineData("Hủy lịch trước một tiếng rưỡi thì nhận lại bao nhiêu?", "vi", 90, 100)]
    public void EachStatedLeadTimeGetsItsTier(string question, string language, int minutes, int rate)
    {
        var fact = Assert.Single(Compute(question, null, language, Corpus));

        Assert.Equal(minutes, fact.Minutes);
        Assert.Equal(rate, fact.Rate);
        Assert.Contains($"{rate}%", fact.Text);
        Assert.Contains(language == "en" ? "a default each facility can configure" : "mỗi bãi có thể cấu hình", fact.Text);
    }

    [Fact]
    public void TheFactStatesTheBoundsOfItsTier()
    {
        var vi = Assert.Single(Compute("Mình hủy chỗ trước 15 phút, lấy lại được mấy phần trăm?", null, "vi", Corpus));
        var en = Assert.Single(Compute("Cancel 30 minutes before the start: refund?", null, "en", Corpus));
        var late = Assert.Single(Compute("Hủy trước 14 phút được hoàn bao nhiêu?", null, "vi", Corpus));

        Assert.Equal("Tự nguyện hủy reservation trước giờ bắt đầu 15 phút: bậc 50% (biên 15 ≤ t < 30 phút; mức mặc định, mỗi bãi có thể cấu hình)", vi.Text);
        Assert.Contains("100% tier (bound t ≥ 30 minutes", en.Text);
        Assert.Contains("bậc 0% (biên t < 15 phút", late.Text);
    }

    [Fact]
    public void SeveralLeadTimesInOneQuestionEachGetAFact()
    {
        var facts = Compute("Hủy trước 14 phút, 20 phút hoặc 40 phút thì mỗi trường hợp hoàn bao nhiêu?",
            null, "vi", Corpus);

        Assert.Equal([(14, 0), (20, 50), (40, 100)], facts.Select(fact => (fact.Minutes, fact.Rate)));
    }

    [Theory]
    [InlineData("Mình tự hủy booking còn 15 phút nữa là tới giờ bắt đầu thì được hoàn bao nhiêu? Còn nếu bãi không phục vụ được thì xử lý ra sao?")]
    [InlineData("I voluntarily cancel my reservation 15 minutes before the start. And if the garage cannot provide the space, what then?")]
    public void AMultiBranchQuestionGetsOnlyTheVoluntaryLeadTime(string question)
    {
        var fact = Assert.Single(Compute(question, null, AnswerLanguage.Detect(question), Corpus));

        Assert.Equal((15, 50), (fact.Minutes, fact.Rate));
    }

    [Theory]
    [InlineData("Hủy lịch đặt chỗ thì được hoàn tiền không?")]
    [InlineData("Cancellation refund policy for reservations?")]
    [InlineData("Nếu bãi hủy lịch đặt của tôi trước 20 phút vì hết chỗ thì sao?")]
    [InlineData("If the garage cancels my booking 20 minutes before the start, what refund applies?")]
    [InlineData("Hủy gói tháng trước 20 phút thì hoàn bao nhiêu?")]
    [InlineData("Đến trễ 20 phút sau giờ bắt đầu rồi hủy thì sao?")]
    [InlineData("Hủy 20 phút thì được bao nhiêu?")]
    [InlineData("Đặt chỗ tối thiểu bao nhiêu phút?")]
    [InlineData("Ngưỡng miễn phí 15 phút tính thế nào?")]
    // Review M1 B1: a range is not the user's lead time.
    [InlineData("If I cancel less than 15 minutes before the start, what is refunded?")]
    [InlineData("Hủy dưới 15 phút trước giờ bắt đầu được hoàn bao nhiêu?")]
    [InlineData("Cancel under 30 minutes before the start: refund?")]
    [InlineData("Hủy trước 30 phút trở lên thì hoàn đủ không?")]
    // Review M1 B2: a time of day is not a lead time.
    [InlineData("Lịch bắt đầu 9 giờ, nếu tôi hủy trước 8 giờ 50 thì được hoàn bao nhiêu?")]
    [InlineData("Lịch bắt đầu 15h, tôi hủy trước 14h45 thì sao?")]
    [InlineData("Hủy trước 14h thì sao?")]
    // Review M1 M1: another canceller, or a passive cancellation with no canceller.
    [InlineData("The owner cancelled my reservation 20 minutes before the start, refund?")]
    [InlineData("Admin hủy lịch của tôi trước 20 phút thì sao?")]
    [InlineData("Hệ thống hủy đặt chỗ trước 20 phút thì hoàn thế nào?")]
    [InlineData("My booking was cancelled 20 minutes before the start. What now?")]
    public void QuestionsWithoutAVoluntaryLeadTimeGetNoFact(string question)
    {
        Assert.Empty(Compute(question, null, AnswerLanguage.Detect(question), Corpus));
    }

    [Fact]
    public void AFollowUpBorrowsTheCancellationOfThePreviousQuestion()
    {
        var fact = Assert.Single(Compute("Còn 40 phút thì sao?", "Hủy trước 20 phút được hoàn bao nhiêu?",
            "vi", Corpus));

        Assert.Equal((40, 100), (fact.Minutes, fact.Rate));
        Assert.Empty(Compute("Còn 40 phút thì sao?", null, "vi", Corpus));
        Assert.Empty(Compute("Còn 40 phút thì sao?", "Cách hủy lịch đặt chỗ?", "vi", Corpus));
        // Review M1 M3: a follow-up about another policy keeps no lead time.
        Assert.Empty(Compute("Đặt chỗ tối thiểu 30 phút phải không?", "Hủy trước 20 phút được hoàn bao nhiêu?", "vi", Corpus));
        Assert.Empty(Compute("Ngưỡng miễn phí 15 phút là gì?", "Hủy trước 20 phút được hoàn bao nhiêu?", "vi", Corpus));
        Assert.Empty(Compute("Còn dưới 15 phút?", "Hủy trước 20 phút được hoàn bao nhiêu?", "vi", Corpus));
    }

    // Review M1 m1: a booking length joined by a bare comma is not a lead time; a list with a conjunction is.
    [Fact]
    public void ABookingLengthBeforeALeadTimeIsNotALeadTime()
    {
        Assert.Equal([20], Compute("I booked 60 minutes, 20 minutes before start I cancel. Refund?", null, "en", Corpus)
            .Select(fact => fact.Minutes));
        Assert.Equal([14, 20, 40], Compute("Hủy 14 phút, 20 phút hoặc 40 phút trước giờ bắt đầu thì hoàn bao nhiêu?", null,
            "vi", Corpus).Select(fact => fact.Minutes));
    }

    // Review M1 m4: an explicit voluntary cancellation keeps its fact next to the facility branch.
    [Fact]
    public void AnExplicitVoluntaryCancellationNextToTheFacilityBranchKeepsItsFact() =>
        Assert.Equal([(20, 50)], Compute("Nếu bãi không có phương án tương thích, tôi tự hủy trước 20 phút thì sao?", null, "vi", Corpus)
            .Select(fact => (fact.Minutes, fact.Rate)));

    [Theory]
    // A reply that moves the user's 15 minutes into the tier below it.
    [InlineData(15, "Tự nguyện hủy trước giờ bắt đầu dưới 15 phút không được hoàn tiền (hoàn 0%). Nếu bãi không phục vụ được thì hoàn 100% giá trị chưa dùng.", true)]
    [InlineData(15, "Hủy đúng 15 phút trước giờ bắt đầu được hoàn 50% số tiền đủ điều kiện.", false)]
    // The tier and its rate in separate clauses of one sentence.
    [InlineData(15, "Theo mức mặc định, khi tự hủy trước giờ bắt đầu dưới 15 phút, tỷ lệ được hoàn là 0%.", true)]
    [InlineData(15, "Theo mức mặc định, khi tự hủy từ 15 phút đến dưới 30 phút trước giờ bắt đầu, tỷ lệ được hoàn là 50%.", false)]
    [InlineData(15, "Mặc định: từ 30 phút trở lên hoàn 100%; từ 15 phút đến dưới 30 phút hoàn 50%; dưới 15 phút hoàn 0%.", false)]
    [InlineData(20, "Mặc định: từ 30 phút trở lên hoàn 100%; từ 15 đến dưới 30 phút hoàn 50%; dưới 15 phút hoàn 0%.", false)]
    [InlineData(20, "Hủy trước 20 phút được hoàn 100%.", true)]
    [InlineData(10, "Hủy trước 15 phút được hoàn 0%.", true)]
    [InlineData(20, "Hủy trước 10 phút được hoàn 50%.", true)]
    [InlineData(20, "Hủy trước 20 phút thuộc bậc giữa của bảng mặc định.", false)]
    [InlineData(29, "Cancelling 29 minutes before the start refunds 100%.", true)]
    [InlineData(29, "Cancelling 29 minutes before the start refunds 50% of the eligible amount collected.", false)]
    [InlineData(0, "Hủy trước 0 phút được hoàn 0%.", false)]
    [InlineData(0, "Hủy trước 0 phút vẫn được hoàn 100%.", true)]
    [InlineData(60, "Hủy trước 1 giờ được hoàn 50%.", true)]
    [InlineData(60, "Hủy trước 60 phút được hoàn 100%.", false)]
    // Review M1 M2: a tier the reply rules out is not a claim.
    [InlineData(20, "Bạn hủy trước 20 phút nên không đạt mức hoàn 100%. Mức của bạn là 50% số tiền đủ điều kiện.", false)]
    [InlineData(20, "Cancelling 20 minutes before the start does not reach the 100% tier. You get 50% of the eligible amount.", false)]
    // Review M1 m2: worded durations in the reply are checked too.
    [InlineData(30, "Hủy trước nửa tiếng được hoàn 50%.", true)]
    [InlineData(15, "Cancelling a quarter of an hour before the start refunds 0%.", true)]
    public void TheReplyIsCheckedAgainstTheComputedTier(int minutes, string reply, bool mismatch)
    {
        var rate = minutes >= 30 ? 100 : minutes >= 15 ? 50 : 0;
        var facts = Array.CreateInstance(FactType, 1);
        facts.SetValue(Activator.CreateInstance(FactType, minutes, rate, "fact"), 0);

        Assert.Equal(mismatch, Invoke("Mismatch", reply, facts) is not null);
    }

    private const string TierQuestion = "Mình tự hủy booking còn 15 phút nữa là tới giờ bắt đầu thì được hoàn bao nhiêu? Còn nếu bãi không phục vụ được thì xử lý ra sao?";
    private const string WrongTier = "Hủy trước giờ bắt đầu dưới 15 phút không được hoàn (0%), số thực tế theo điều khoản và xác minh.";
    private const string RightTier = "Hủy đúng 15 phút trước giờ bắt đầu được hoàn 50% số tiền đủ điều kiện, số thực tế theo điều khoản và xác minh.";

    [Fact]
    public async Task AWrongTierIsRewrittenOnceWithTheComputedFact()
    {
        var bodies = new ConcurrentQueue<string>();
        using var transport = Provider(bodies, WrongTier, RightTier);
        var logs = new CapturedLogs();
        await using var host = await Start("guest", transport, logs: logs);

        var answer = await Data(await host.PostGuest(TierQuestion));

        Assert.Equal("ai", answer.GetProperty("mode").GetString());
        Assert.Equal(RightTier, answer.GetProperty("content").GetString());
        var sent = bodies.ToArray();
        Assert.Equal(2, sent.Length);
        var facts = Assert.Single(Facts(sent[0]));
        Assert.Contains("50%", facts);
        Assert.DoesNotContain("revision", sent[0], StringComparison.OrdinalIgnoreCase);
        Assert.Contains("contradicts computedFacts", sent[1]);
        Assert.Equal(facts, Assert.Single(Facts(sent[1])));
        var line = Assert.Single(logs.Lines(TraceCategory));
        Assert.Contains("RepairTrigger: policy_mismatch", line);
        Assert.Contains("Repair: accepted", line);
        Assert.Contains("FallbackReason: none", line);
    }

    [Fact]
    public async Task AWrongTierAfterTheRewriteFallsBack()
    {
        var bodies = new ConcurrentQueue<string>();
        using var transport = Provider(bodies, WrongTier, WrongTier);
        var logs = new CapturedLogs();
        await using var host = await Start("guest", transport, logs: logs);

        var answer = await Data(await host.PostGuest(TierQuestion));

        Assert.Equal(2, bodies.Count);
        Assert.NotEqual("ai", answer.GetProperty("mode").GetString());
        Assert.DoesNotContain(WrongTier, answer.GetProperty("content").GetString());
        var line = Assert.Single(logs.Lines(TraceCategory));
        Assert.Contains("Repair: rejected", line);
        Assert.Contains("FallbackReason: policy_mismatch", line);
    }

    [Fact]
    public async Task AQuestionWithoutALeadTimeSendsNoFacts()
    {
        var bodies = new ConcurrentQueue<string>();
        using var transport = Provider(bodies, RightTier);
        await using var host = await Start("guest", transport);

        await Data(await host.PostGuest("Hủy lịch đặt chỗ thì được hoàn tiền không?"));

        var body = Assert.Single(bodies);
        Assert.Empty(Facts(body));
        Assert.DoesNotContain("\"computedFacts\"", Input(body));
    }

    [Fact]
    public async Task AChatFollowUpCannotBorrowPreviousQuestionForComputedFacts()
    {
        var bodies = new ConcurrentQueue<string>();
        using var transport = Provider(bodies,
            "Hủy trước 20 phút được hoàn 50% số tiền đủ điều kiện, theo điều khoản và xác minh.",
            "Hủy trước 40 phút được hoàn 100% số tiền đủ điều kiện, theo điều khoản và xác minh.");
        await using var host = await Start("driver", transport);
        var conversation = await host.OpenConversation();

        // Mixed facility/voluntary scopes deliberately remain LLM; a single tier now answers locally.
        var first = await Data(await host.PostChat(conversation, "Tôi tự hủy trước 20 phút, còn nếu bãi không phục vụ được thì sao?", 0));
        var second = await Data(await host.PostChat(conversation, "Còn 40 phút thì sao?", first.GetProperty("revision").GetInt64()));

        Assert.Equal("ai", second.GetProperty("answer").GetProperty("mode").GetString());
        var sent = bodies.ToArray();
        Assert.Equal(2, sent.Length);
        Assert.Contains("50%", Assert.Single(Facts(sent[0])));
        Assert.Empty(Facts(sent[1]));
    }

    private static object? Invoke(string method, params object?[] arguments) =>
        PolicyFacts.GetMethod(method, BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, arguments);

    private static int Int(object value, string property) => (int)value.GetType().GetProperty(property)!.GetValue(value)!;

    private static (int Minutes, int Rate, string Text)[] Compute(string question, string? previous, string language,
        PublicKnowledge knowledge) =>
        ((System.Collections.IEnumerable)Invoke("Compute", question, previous, language, knowledge)!).Cast<object>()
            .Select(fact => (Int(fact, "Minutes"), Int(fact, "Rate"), (string)FactType.GetProperty("Text")!.GetValue(fact)!))
            .ToArray();

    // The computedFacts array of the model input inside the Gemini request body.
    private static string[] Facts(string body)
    {
        using var request = JsonDocument.Parse(Input(body));
        return request.RootElement.TryGetProperty("computedFacts", out var facts)
            ? facts.EnumerateArray().Select(fact => fact.GetString()!).ToArray() : [];
    }

    private static string Input(string body)
    {
        using var wire = JsonDocument.Parse(body);
        return wire.RootElement.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString()!;
    }

    // Each call returns the next scripted answer citing the cancellation article; the last one repeats.
    private static KnowledgeChatProviderTransport Provider(ConcurrentQueue<string> bodies, params string[] replies) =>
        new(async (request, ct) =>
        {
            bodies.Enqueue(await request.Content!.ReadAsStringAsync(ct));
            var text = JsonSerializer.Serialize(new
            {
                kind = "answer", reply = replies[Math.Min(bodies.Count, replies.Length) - 1],
                sourceIds = new[] { "cancellation-refund-guide" }
            });
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new
                {
                    candidates = new[] { new { finishReason = "STOP", content = new { role = "model", parts = new[] { new { text } } } } }
                })
            };
        });
}
