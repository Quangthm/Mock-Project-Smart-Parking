using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using SmartParking.IoTService.Application.Assistant.Knowledge;
using static SmartParking.IoTService.Tests.KnowledgeChatPipelineHost;

namespace SmartParking.IoTService.Tests;

// SPARK-273 TJ Mục 2: when the provider cannot answer on the llm path (error, timeout, no candidate), the reply is the
// role fallback of TH plus a short busy note. The legacy retrieval (multi-intent question, article passages) is not run.
public sealed class KnowledgeChatUnavailableTests
{
    // Two requests in one message: the legacy pipeline asks "Which request would you like help with first?".
    private const string TwoRequests = "How do I book a parking space? How do I pay for it?";
    private const string LegacyMultiple = "Which request would you like help with first?";
    private const string Busy = "temporarily busy";
    private static readonly FaqLlmOptions Fast = new()
    {
        RetryDelay = TimeSpan.FromMilliseconds(20), AttemptTimeout = TimeSpan.FromMilliseconds(300), AiTimeout = TimeSpan.FromSeconds(3)
    };

    [Fact]
    public async Task TheLegacyPipelineAnswersTheExampleWithItsMultiIntentQuestion()
    {
        await using var host = await Start("guest", Provider(new(), "unavailable"), pipeline: "legacy");

        var answer = await Ask(host, "guest", TwoRequests);

        Assert.Equal(LegacyMultiple, answer.GetProperty("content").GetString());
    }

    [Theory]
    [InlineData("guest", "unavailable", "provider_error")]
    [InlineData("operator", "unavailable", "provider_error")]
    [InlineData("driver", "unavailable", "provider_error")]
    [InlineData("owner", "unavailable", "provider_error")]
    [InlineData("admin", "unavailable", "provider_error")]
    [InlineData("guest", "timeout", "timeout")]
    [InlineData("operator", "timeout", "timeout")]
    [InlineData("driver", "timeout", "timeout")]
    [InlineData("owner", "timeout", "timeout")]
    [InlineData("admin", "timeout", "timeout")]
    [InlineData("guest", "none", "no_candidates")]
    [InlineData("operator", "none", "no_candidates")]
    [InlineData("driver", "none", "no_candidates")]
    [InlineData("owner", "none", "no_candidates")]
    [InlineData("admin", "none", "no_candidates")]
    public async Task AnUnavailableProviderGetsTheBusyFallbackInsteadOfTheLegacyReply(string role, string failure, string reason)
    {
        var calls = new ConcurrentQueue<string>();
        var logs = new FaqTraceLogs();
        await using var host = await Start(role, Provider(calls, failure), llm: Fast, logs: logs);
        if (failure == "none") host.Settings.State = host.Settings.State with { Providers = [], Keys = [] };

        var answer = await Ask(host, role, TwoRequests);

        var content = answer.GetProperty("content").GetString()!;
        Assert.Equal("system", answer.GetProperty("mode").GetString());
        Assert.Empty(answer.GetProperty("sources").EnumerateArray());
        Assert.Contains(Busy, content);
        Assert.DoesNotContain(LegacyMultiple, content);
        Assert.DoesNotContain("could not answer this question yet. Try asking in another way", content);
        var line = Assert.Single(logs.Lines);
        Assert.Contains("Role: " + role, line);
        Assert.Contains("FallbackReason: " + reason, line);
        if (failure == "none") Assert.Empty(calls);
    }

    [Theory]
    [InlineData("driver", "Please cancel my booking for me", "Help → Support")]
    [InlineData("owner", "Please cancel my booking for me", "Driver account")]
    [InlineData("admin", "Please cancel my booking for me", "Driver account")]
    [InlineData("guest", "Please open the gate for me", "Gate Check-Out")]
    [InlineData("operator", "Please open the gate for me", "Gate Check-Out")]
    // No route for this role and action: refusal and busy note only.
    [InlineData("driver", "Please change the price for me", null)]
    public async Task AnActionRequestKeepsTheRefusalAndTheRoleRouteBeforeTheBusyNote(string role, string message, string? route)
    {
        await using var host = await Start(role, Provider(new(), "unavailable"), llm: Fast);

        var content = (await Ask(host, role, message)).GetProperty("content").GetString()!;

        Assert.StartsWith("Chat does not perform this action.", content);
        if (route is null)
            Assert.Equal("Chat does not perform this action. The assistant is temporarily busy; for other questions, please try again in a few minutes.", content);
        else Assert.Contains(route, content);
        Assert.EndsWith("The assistant is temporarily busy; for other questions, please try again in a few minutes.", content);
    }

    // A non-recoverable provider rejection makes the generator throw instead of falling back.
    [Theory]
    [InlineData("guest", 400)]
    [InlineData("operator", 404)]
    [InlineData("driver", 400)]
    public async Task AProviderRejectionThatThrowsAlsoGetsTheBusyFallback(string role, int status)
    {
        var calls = new ConcurrentQueue<string>();
        var logs = new FaqTraceLogs();
        using var transport = new KnowledgeChatProviderTransport((request, _) =>
        {
            calls.Enqueue(request.RequestUri!.AbsolutePath);
            return Task.FromResult(new HttpResponseMessage((HttpStatusCode)status));
        });
        await using var host = await Start(role, transport, llm: Fast, logs: logs);

        var answer = await Ask(host, role, TwoRequests);

        Assert.Equal("system", answer.GetProperty("mode").GetString());
        Assert.Contains(Busy, answer.GetProperty("content").GetString());
        Assert.Single(calls);
        var line = Assert.Single(logs.Lines);
        Assert.Contains("FallbackReason: provider_error", line);
        Assert.Contains($"ProviderStatus: {status};", line);
    }

    // The first reply names another role's screen; the rewrite is rejected by the provider.
    [Fact]
    public async Task ARewriteThatThrowsEndsInTheBusyFallback()
    {
        var calls = new ConcurrentQueue<string>();
        var logs = new FaqTraceLogs();
        using var transport = new KnowledgeChatProviderTransport((request, _) =>
        {
            calls.Enqueue(request.RequestUri!.AbsolutePath);
            return Task.FromResult(calls.Count == 1
                ? Reply("Open Cashier POS Terminal to compare vehicle types.")
                : new HttpResponseMessage(HttpStatusCode.BadRequest));
        });
        await using var host = await Start("guest", transport, llm: Fast, logs: logs);

        var answer = await Ask(host, "guest", "Which vehicle types does SmartPark support?");

        Assert.Equal("system", answer.GetProperty("mode").GetString());
        Assert.Contains(Busy, answer.GetProperty("content").GetString());
        Assert.Equal(2, calls.Count);
        var line = Assert.Single(logs.Lines);
        Assert.Contains("RepairTrigger: wrong_screen", line);
        Assert.Contains("Repair: failed", line);
        Assert.Contains("FallbackReason: provider_error", line);
    }

    // The chat request stops being dispatchable while the provider fails: nothing, not even the busy note, is delivered.
    [Fact]
    public async Task AChatRequestThatCanNoLongerBeDeliveredGetsNoBusyReply()
    {
        KnowledgeChatPipelineHost? current = null;
        using var transport = new KnowledgeChatProviderTransport((_, _) =>
        {
            current!.Advance(TimeSpan.FromHours(1)); // Past the request deadline: DispatchAllowed turns false.
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        });
        await using var host = await Start("driver", transport, llm: Fast);
        current = host;
        var conversation = await host.OpenConversation();
        var request = Guid.NewGuid();

        using var response = await host.PostChat(conversation, TwoRequests, 0, request);

        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(Busy, body);
        var transcript = await host.Get($"{Conversations}/{conversation}/messages");
        Assert.DoesNotContain(Busy, await transcript.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task TheVietnameseBusyNoteFollowsAVietnameseQuestion()
    {
        await using var host = await Start("guest", Provider(new(), "unavailable"), llm: Fast);

        var content = (await Data(await host.PostGuestWith("SmartPark hỗ trợ những loại xe nào?", bearer: null)))
            .GetProperty("content").GetString()!;

        Assert.Contains("Trợ lý đang tạm thời bận", content);
        Assert.Contains("thử lại sau ít phút", content);
    }

    private static async Task<JsonElement> Ask(KnowledgeChatPipelineHost host, string role, string question)
    {
        if (role is "guest" or "operator") return await Data(await host.PostGuest(question));
        var conversation = await host.OpenConversation();
        var result = await Data(await host.PostChat(conversation, question, 0));
        Assert.Equal("completed", result.GetProperty("state").GetString());
        return result.GetProperty("answer");
    }

    private static HttpResponseMessage Reply(string reply) => new(HttpStatusCode.OK)
    {
        Content = System.Net.Http.Json.JsonContent.Create(new
        {
            candidates = new[] { new { finishReason = "STOP", content = new { role = "model", parts = new[] {
                new { text = JsonSerializer.Serialize(new { kind = "answer", reply, sourceIds = new[] { "vehicle-guide" } }) } } } } }
        })
    };

    private static KnowledgeChatProviderTransport Provider(ConcurrentQueue<string> calls, string failure) => new(async (request, ct) =>
    {
        calls.Enqueue(request.RequestUri!.AbsolutePath);
        if (failure == "timeout") await Task.Delay(Timeout.InfiniteTimeSpan, ct);
        return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
    });
}
