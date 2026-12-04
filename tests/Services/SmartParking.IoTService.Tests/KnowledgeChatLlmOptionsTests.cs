using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using SmartParking.IoTService.Application.Assistant.Chat;
using SmartParking.IoTService.Application.Assistant.Guest;
using SmartParking.IoTService.Application.Assistant.Knowledge;
using SmartParking.IoTService.Application.Assistant.Management;
using SmartParking.IoTService.Infrastructure.Assistant.Guest;
using static SmartParking.IoTService.Tests.KnowledgeChatPipelineHost;

namespace SmartParking.IoTService.Tests;

// SPARK-273 T9: llm failover bounds, Gemini thinking level and the digit rule of the legacy fallback.
public sealed class KnowledgeChatLlmOptionsTests
{
    private const string VehicleQuestion = "Which vehicle types does SmartPark support?";
    private const string ProviderReply = "Synthetic guidance based on the published articles.";
    private const string SensitiveVi = "Vui lòng không gửi thông tin cá nhân hoặc mã bí mật. Hãy hỏi về SmartPark mà không kèm thông tin đó.";
    private static readonly string[] SourceIds = ["vehicle-guide", "discovery-guide", "support-guide"];
    private static readonly Func<string, string?, bool, string?> RestrictedIntent = typeof(GuestHandlers).Assembly
        .GetType("SmartParking.IoTService.Application.Assistant.Guest.GuestIntents", throwOnError: true)!
        .GetMethod("RestrictedIntent", BindingFlags.Static | BindingFlags.NonPublic)!
        .CreateDelegate<Func<string, string?, bool, string?>>();

    [Fact]
    public void DefaultsMatchTheReviewedLatencyProfile()
    {
        var options = new FaqLlmOptions();
        Assert.Equal(2, options.MaximumAttempts);
        Assert.Equal(TimeSpan.FromSeconds(15), options.AttemptTimeout);
        Assert.Equal(TimeSpan.FromSeconds(18), options.AiTimeout);
        Assert.Null(options.TotalTimeout);
        Assert.Equal("LOW", options.ThinkingLevel);
        Assert.Equal(TimeSpan.FromSeconds(20), options.Failover(new GuestOptions().TimeoutMilliseconds).TotalTimeout);
        Assert.Equal(TimeSpan.FromSeconds(25), options.Failover(new ChatOptions().DeadlineMilliseconds).TotalTimeout);
        // Legacy keeps its own shared bounds.
        Assert.Equal(TimeSpan.FromSeconds(7), new ManagedFailoverOptions().AttemptTimeout);
    }

    [Fact]
    public async Task ConfigurationBindsLlmOptions()
    {
        using var transport = Provider(new());
        await using var host = await Start("guest", transport, configuration: new Dictionary<string, string?>
        {
            ["Assistant:Faq:Llm:MaximumAttempts"] = "1",
            ["Assistant:Faq:Llm:AttemptTimeoutSeconds"] = "12",
            ["Assistant:Faq:Llm:AiTimeoutSeconds"] = "16",
            ["Assistant:Faq:Llm:TotalTimeoutSeconds"] = "19",
            ["Assistant:Faq:Llm:ThinkingLevel"] = "minimal"
        });

        var options = host.Services.GetRequiredService<FaqLlmOptions>();
        Assert.Equal(1, options.MaximumAttempts);
        Assert.Equal(TimeSpan.FromSeconds(12), options.AttemptTimeout);
        Assert.Equal(TimeSpan.FromSeconds(16), options.AiTimeout);
        Assert.Equal(TimeSpan.FromSeconds(19), options.TotalTimeout);
        Assert.Equal("MINIMAL", options.ThinkingLevel);
    }

    [Theory]
    [InlineData("Assistant:Faq:Llm:ThinkingLevel", "NONE")]
    [InlineData("Assistant:Faq:Llm:TotalTimeoutSeconds", "15")]
    [InlineData("Assistant:Faq:Llm:MaximumAttempts", "4")]
    public async Task InvalidLlmOptionsFailAtStartup(string key, string value)
    {
        using var transport = Provider(new());
        await Assert.ThrowsAnyAsync<ArgumentException>(async () =>
        {
            await using var host = await Start("guest", transport, configuration: new Dictionary<string, string?> { [key] = value });
        });
    }

    [Fact]
    public void ShortSurfaceBudgetKeepsAFallbackReserve()
    {
        var failover = new FaqLlmOptions().Failover(800);
        Assert.Equal(TimeSpan.FromMilliseconds(800), failover.TotalTimeout);
        Assert.Equal(TimeSpan.FromMilliseconds(720), failover.AiTimeout);
    }

    [Theory]
    [InlineData("guest")]
    [InlineData("driver")]
    public async Task LlmWaitsBeyondTheLegacyAttemptTimeout(string role)
    {
        var calls = new ConcurrentQueue<string>();
        using var transport = Provider(calls, async ct =>
        {
            await Task.Delay(TimeSpan.FromSeconds(2.5), ct);
            return ModelAnswer(ProviderReply);
        });
        // Legacy attempts stop after 1 s; the llm profile keeps its 15 s default.
        await using var host = await Start(role, transport, attemptTimeout: TimeSpan.FromSeconds(1), llm: new FaqLlmOptions());

        var answer = await Ask(host, role, VehicleQuestion);

        Assert.Single(calls);
        Assert.Equal("ai", answer.GetProperty("mode").GetString());
        Assert.Equal(ProviderReply, answer.GetProperty("content").GetString());
    }

    [Theory]
    [InlineData(null, "LOW")]
    [InlineData("MINIMAL", "MINIMAL")]
    public async Task GeminiThinkingLevelFollowsOptions(string? configured, string expected)
    {
        string? sent = null;
        using var transport = new KnowledgeChatProviderTransport(async (request, ct) =>
        {
            using var wire = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            sent = wire.RootElement.GetProperty("generationConfig").GetProperty("thinkingConfig").GetProperty("thinkingLevel").GetString();
            return ModelAnswer(ProviderReply);
        });
        var factory = configured is null
            ? new GuestAnswerFactory(transport)
            : new GuestAnswerFactory(transport, faqLlm: new FaqLlmOptions { ThinkingLevel = configured });
        var request = new KnowledgeChatRequest("Q", "en", "guest", "Use Knowledge.", "## [common]",
            [new("vehicle-guide", "v", "Vehicles", "Cars."), new("support-guide", "v", "Support", "Help."),
                new("discovery-guide", "v", "Discovery", "Find.")], []);

        await factory.CreateKnowledgeChat(request, new("v", "f", []), _ => throw new InvalidOperationException())
            .GenerateAsync("gemini", "gemini-3.1-flash-lite", "synthetic-provider-key", "Q", default);

        Assert.Equal(expected, sent);
    }

    // In the full legacy resolver the two review examples match a policy before the digit rule;
    // the other three reached it and were answered as "sensitive" before T9.
    [Theory]
    [InlineData("đặt trước tối đa 7 ngày")]
    [InlineData("hủy trước 30 phút được hoàn bao nhiêu")]
    [InlineData("Gửi xe 2 giờ thì tính phí thế nào")]
    [InlineData("Đến trễ 10 phút thì sao")]
    [InlineData("Mua gói 1 tháng cần gì")]
    public void DigitRuleIsSkippedOnlyWhenTheGuardCleared(string question)
    {
        Assert.NotEqual("sensitive", RestrictedIntent(question, null, true));
        Assert.Equal("sensitive", RestrictedIntent("mat khau 123", null, true));
    }

    [Theory]
    [InlineData("guest", "đặt trước tối đa 7 ngày")]
    [InlineData("guest", "hủy trước 30 phút được hoàn bao nhiêu")]
    [InlineData("guest", "Gửi xe 2 giờ thì tính phí thế nào")]
    [InlineData("guest", "Đến trễ 10 phút thì sao")]
    [InlineData("driver", "đặt trước tối đa 7 ngày")]
    [InlineData("driver", "hủy trước 30 phút được hoàn bao nhiêu")]
    [InlineData("driver", "Gửi xe 2 giờ thì tính phí thế nào")]
    [InlineData("driver", "Mua gói 1 tháng cần gì")]
    public async Task LlmFallbackDoesNotTreatDigitsAsSecrets(string role, string question)
    {
        var calls = new ConcurrentQueue<string>();
        using var transport = Provider(calls, _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));
        await using var host = await Start(role, transport);

        var answer = await Ask(host, role, question);

        if (question == "đặt trước tối đa 7 ngày")
        {
            AssistantContainmentAssertions.Check(answer, "vi");
            Assert.Empty(calls);
            return;
        }
        if (question == "hủy trước 30 phút được hoàn bao nhiêu")
        {
            // P0-2: a single published refund tier is now answered without provider dispatch.
            Assert.Empty(calls);
            Assert.Equal("knowledge", answer.GetProperty("mode").GetString());
            Assert.Contains("30 phút", answer.GetProperty("content").GetString());
            Assert.Contains("100%", answer.GetProperty("content").GetString());
            return;
        }
        // SPARK-273 TJ: a 503 is retried once on the same candidate before the fallback.
        Assert.Equal(2, calls.Count);
        var content = answer.GetProperty("content").GetString()!;
        Assert.NotEqual(SensitiveVi, content);
        Assert.DoesNotContain("Please do not send personal details", content);
        // SPARK-273 TJ: the provider failed, so the reply is the busy fallback (no legacy article) whatever the topic.
        Assert.Equal("system", answer.GetProperty("mode").GetString());
        Assert.True(content.Contains("tạm thời bận") || content.Contains("temporarily busy"), content);
    }

    [Fact]
    public async Task LegacyPipelineKeepsTheDigitRule()
    {
        var calls = new ConcurrentQueue<string>();
        using var transport = Provider(calls);
        await using var host = await Start("guest", transport, pipeline: "legacy");

        var answer = await Ask(host, "guest", "Gửi xe 2 giờ thì tính phí thế nào");

        Assert.Empty(calls);
        Assert.Contains("Please do not send personal details", answer.GetProperty("content").GetString());
    }

    private static async Task<JsonElement> Ask(KnowledgeChatPipelineHost host, string role, string question)
    {
        if (role == "guest") return await Data(await host.PostGuest(question));
        var conversation = await host.OpenConversation();
        var result = await Data(await host.PostChat(conversation, question, 0));
        Assert.Equal("completed", result.GetProperty("state").GetString());
        return result.GetProperty("answer");
    }

    private static KnowledgeChatProviderTransport Provider(ConcurrentQueue<string> calls,
        Func<CancellationToken, Task<HttpResponseMessage>>? respond = null) => new(async (request, ct) =>
    {
        calls.Enqueue(request.RequestUri!.AbsolutePath);
        return respond is null ? ModelAnswer(ProviderReply) : await respond(ct);
    });

    private static HttpResponseMessage ModelAnswer(string reply) => new(HttpStatusCode.OK)
    {
        Content = JsonContent.Create(new
        {
            candidates = new[] { new { finishReason = "STOP", content = new { role = "model", parts = new[] {
                new { text = JsonSerializer.Serialize(new { kind = "answer", reply, sourceIds = SourceIds }) } } } } }
        })
    };
}
