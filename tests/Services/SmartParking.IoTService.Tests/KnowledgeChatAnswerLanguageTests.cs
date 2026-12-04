using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using SmartParking.IoTService.Application.Assistant.Knowledge;
using static SmartParking.IoTService.Tests.KnowledgeChatPipelineHost;

namespace SmartParking.IoTService.Tests;

// SPARK-273 TJ Mục 3: on the llm path the answer language follows an explicit instruction, then the language the
// current question is written in; the conversation or request locale only when that cannot be told. A reply clearly
// written in the other language gets one rewrite (RepairTrigger: language).
public sealed class KnowledgeChatAnswerLanguageTests
{
    private const string EnglishReply = "SmartPark supports cars and motorbikes; check the vehicle type before booking.";
    private const string VietnameseReply = "SmartPark hỗ trợ ô tô và xe máy; bạn nên kiểm tra loại xe trước khi đặt chỗ.";
    private static readonly FaqLlmOptions Fast = new() { RetryDelay = TimeSpan.FromMilliseconds(20) };

    [Theory]
    // A Vietnamese conversation, an English question: English.
    [InlineData("vi", "Which vehicle types can I park with SmartPark?", "en")]
    // An English conversation, Vietnamese without marks: Vietnamese.
    [InlineData("en", "xe nao duoc gui o SmartPark vay", "vi")]
    // Vietnamese sentence with English screen labels: not English.
    [InlineData("en", "Loại xe được hỗ trợ xem ở Booking → Current booking hay ở đâu?", "vi")]
    // An explicit instruction wins over the question's language.
    [InlineData("vi", "Xe nào được gửi ở SmartPark? Answer in English.", "en")]
    // Nothing to tell: the conversation locale, also when only screen labels are given (review R3).
    [InlineData("vi", "SmartPark?", "vi")]
    [InlineData("vi", "Current booking", "vi")]
    [InlineData("vi", "My Vehicles o dau", "vi")]
    [InlineData("en", "Current booking", "en")]
    public async Task ChatAnswerLanguageFollowsTheQuestion(string conversationLocale, string question, string expected)
    {
        var bodies = new ConcurrentQueue<string>();
        await using var host = await Start("driver", Provider(bodies, expected == "en" ? EnglishReply : VietnameseReply), llm: Fast);
        var conversation = await host.OpenConversation(conversationLocale);

        var result = await Data(await host.PostChat(conversation, question, 0));

        Assert.Equal("completed", result.GetProperty("state").GetString());
        Assert.Equal(expected, AnswerLanguageOf(Assert.Single(bodies)));
    }

    [Theory]
    [InlineData("Which vehicle types can I park with SmartPark?", "en")]
    [InlineData("xe nao duoc gui o SmartPark vay", "vi")]
    [InlineData("Gate Check-Out ở đâu vậy?", "vi")]
    public async Task GuestAnswerLanguageFollowsTheQuestionNotTheRequestLocale(string question, string expected)
    {
        var bodies = new ConcurrentQueue<string>();
        await using var host = await Start("guest", Provider(bodies, expected == "en" ? EnglishReply : VietnameseReply), llm: Fast);

        // PostGuest sends locale "en"; a Vietnamese question still gets a Vietnamese answer.
        await Data(await host.PostGuest(question));

        Assert.Equal(expected, AnswerLanguageOf(Assert.Single(bodies)));
    }

    [Theory]
    [InlineData("guest")]
    [InlineData("driver")]
    public async Task AReplyInTheOtherLanguageIsRewrittenOnce(string role)
    {
        var bodies = new ConcurrentQueue<string>();
        var logs = new FaqTraceLogs();
        await using var host = await Start(role, Provider(bodies, VietnameseReply, EnglishReply), llm: Fast, logs: logs);

        var answer = await Ask(host, role, "Which vehicle types can I park with SmartPark?");

        Assert.Equal(EnglishReply, answer.GetProperty("content").GetString());
        Assert.Equal(2, bodies.Count);
        Assert.Contains("English", RevisionOf(bodies.Last()));
        var line = Assert.Single(logs.Lines);
        Assert.Contains("RepairTrigger: language", line);
        Assert.Contains("Repair: accepted", line);
        Assert.Contains("FallbackReason: none", line);
    }

    [Fact]
    public async Task ARewriteStillInTheOtherLanguageIsDeliveredInsteadOfTheLegacyText()
    {
        var bodies = new ConcurrentQueue<string>();
        var logs = new FaqTraceLogs();
        await using var host = await Start("guest", Provider(bodies, VietnameseReply), llm: Fast, logs: logs);

        var answer = await Data(await host.PostGuest("Which vehicle types can I park with SmartPark?"));

        Assert.Equal("ai", answer.GetProperty("mode").GetString());
        Assert.Equal(VietnameseReply, answer.GetProperty("content").GetString());
        Assert.Equal(2, bodies.Count);
        var line = Assert.Single(logs.Lines);
        Assert.Contains("RepairTrigger: language", line);
        Assert.Contains("Repair: kept", line);
        Assert.Contains("FallbackReason: none", line);
    }

    // The first reply passed every content check; a rewrite that cannot be delivered never replaces it (review R3).
    [Theory]
    [InlineData("unavailable")]
    [InlineData("wrong_screen")]
    public async Task AFailedLanguageRewriteKeepsTheFirstReply(string failure)
    {
        var bodies = new ConcurrentQueue<string>();
        var logs = new FaqTraceLogs();
        using var transport = new KnowledgeChatProviderTransport(async (request, ct) =>
        {
            bodies.Enqueue(await request.Content!.ReadAsStringAsync(ct));
            if (bodies.Count == 1) return Model(VietnameseReply);
            return failure == "unavailable"
                ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
                : Model("Open Cashier POS Terminal to compare vehicle types.");
        });
        await using var host = await Start("guest", transport, llm: Fast with { RetryDelay = null }, logs: logs);

        var answer = await Data(await host.PostGuest("Which vehicle types can I park with SmartPark?"));

        Assert.Equal("ai", answer.GetProperty("mode").GetString());
        Assert.Equal(VietnameseReply, answer.GetProperty("content").GetString());
        Assert.Equal(2, bodies.Count);
        var line = Assert.Single(logs.Lines);
        Assert.Contains("RepairTrigger: language", line);
        Assert.Contains("Repair: kept", line);
        Assert.Contains("FallbackReason: none", line);
    }

    [Fact]
    public async Task AVietnameseReplyWithEnglishScreenLabelsIsNotRewritten()
    {
        var bodies = new ConcurrentQueue<string>();
        var logs = new FaqTraceLogs();
        const string reply = "Bạn mở Booking → Current booking để xem loại xe và điều khoản của lịch đặt.";
        await using var host = await Start("driver", Provider(bodies, reply), llm: Fast, logs: logs);

        await Ask(host, "driver", "Loại xe của lịch đặt xem ở đâu?");

        Assert.Single(bodies);
        Assert.Contains("RepairTrigger: none", Assert.Single(logs.Lines));
    }

    private static async Task<JsonElement> Ask(KnowledgeChatPipelineHost host, string role, string question)
    {
        if (role == "guest") return await Data(await host.PostGuest(question));
        var conversation = await host.OpenConversation();
        var result = await Data(await host.PostChat(conversation, question, 0));
        Assert.Equal("completed", result.GetProperty("state").GetString());
        return result.GetProperty("answer");
    }

    private static JsonElement Input(string body)
    {
        using var wire = JsonDocument.Parse(body);
        var text = wire.RootElement.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString()!;
        using var input = JsonDocument.Parse(text);
        return input.RootElement.Clone();
    }

    private static string AnswerLanguageOf(string body) => Input(body).GetProperty("answerLanguage").GetString()!;

    private static string RevisionOf(string body) => Input(body).GetProperty("revisionRequest").GetRawText();

    private static HttpResponseMessage Model(string reply) => new(HttpStatusCode.OK)
    {
        Content = JsonContent.Create(new
        {
            candidates = new[] { new { finishReason = "STOP", content = new { role = "model", parts = new[] { new { text =
                JsonSerializer.Serialize(new { kind = "answer", reply, sourceIds = new[] { "vehicle-guide" } }) } } } } }
        })
    };

    // Each call returns the next scripted reply; the last one repeats.
    private static KnowledgeChatProviderTransport Provider(ConcurrentQueue<string> bodies, params string[] replies) => new(async (request, ct) =>
    {
        bodies.Enqueue(await request.Content!.ReadAsStringAsync(ct));
        var reply = replies[Math.Min(bodies.Count, replies.Length) - 1];
        var text = JsonSerializer.Serialize(new { kind = "answer", reply, sourceIds = new[] { "vehicle-guide" } });
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new
            {
                candidates = new[] { new { finishReason = "STOP", content = new { role = "model", parts = new[] { new { text } } } } }
            })
        };
    });
}
