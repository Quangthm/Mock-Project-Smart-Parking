using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using SmartParking.IoTService.Application.Assistant.Guest;
using SmartParking.IoTService.Application.Assistant.Knowledge;
using static SmartParking.IoTService.Tests.KnowledgeChatPipelineHost;

namespace SmartParking.IoTService.Tests;

// SPARK-273 TJ Mục 1: on the llm path one provider error does not block the following requests, a transient error
// is retried once, and the FAQ line names how each provider call ended (never its content).
public sealed class ProviderResilienceHttpTests
{
    private const string Question = "Which vehicle types does SmartPark support?";
    private const string Reply = "Synthetic guidance based on the published vehicle article.";
    private static readonly FaqLlmOptions Fast = new() { RetryDelay = TimeSpan.FromMilliseconds(20) };

    [Theory]
    [InlineData("guest")]
    [InlineData("driver")]
    public async Task ASingle503IsRetriedOnceAndAnswersFromTheModel(string role)
    {
        var calls = new ConcurrentQueue<string>();
        using var transport = Provider(calls, call => call == 1 ? Status(HttpStatusCode.ServiceUnavailable) : Answer());
        var logs = new FaqTraceLogs();
        await using var host = await Start(role, transport, llm: Fast, logs: logs);

        var answer = await Ask(host, role, Question);

        Assert.Equal("ai", answer.GetProperty("mode").GetString());
        Assert.Equal(Reply, answer.GetProperty("content").GetString());
        Assert.Equal(2, calls.Count);
        var line = Assert.Single(logs.Lines);
        Assert.Contains("ProviderCalls: 2; ProviderStatus: 503,ok;", line);
        Assert.Contains("FallbackReason: none", line);
    }

    [Fact]
    public async Task AFailedRequestDoesNotBlockTheNextOne()
    {
        // The retry has no budget here (AI budget shorter than delay + reserve), so a request is one failed call.
        var calls = new ConcurrentQueue<string>();
        using var transport = Provider(calls, call => call == 1 ? Status(HttpStatusCode.ServiceUnavailable) : Answer());
        var logs = new FaqTraceLogs();
        await using var host = await Start("guest", transport, llm: Fast with
        {
            AiTimeout = TimeSpan.FromSeconds(1), AttemptTimeout = TimeSpan.FromSeconds(1)
        }, logs: logs);

        var first = await Ask(host, "guest", Question);
        var next = await Ask(host, "guest", Question);

        Assert.NotEqual("ai", first.GetProperty("mode").GetString());
        Assert.Equal("ai", next.GetProperty("mode").GetString());
        Assert.Equal(2, calls.Count);
        Assert.Contains("ProviderStatus: 503;", logs.Lines[0]);
        Assert.Contains("FallbackReason: provider_error", logs.Lines[0]);
        Assert.Contains("ProviderStatus: ok;", logs.Lines[1]);
    }

    [Fact]
    public async Task OnlyConsecutiveFailuresCoolTheModelAndOnlyBriefly()
    {
        var calls = new ConcurrentQueue<string>();
        using var transport = Provider(calls, _ => Status(HttpStatusCode.ServiceUnavailable));
        var logs = new FaqTraceLogs();
        await using var host = await Start("guest", transport, llm: Fast, logs: logs);

        await Ask(host, "guest", Question);
        Assert.Equal(2, calls.Count); // The 503 and its retry: two consecutive failures.
        await Ask(host, "guest", Question);
        Assert.Equal(2, calls.Count); // Cooling: no call.
        host.Advance(TimeSpan.FromSeconds(16));
        await Ask(host, "guest", Question);
        Assert.Equal(3, calls.Count); // After 15 s one trial call; it failed, so the model cools again.

        Assert.Contains("ProviderStatus: 503,503;", logs.Lines[0]);
        Assert.Contains("ProviderCalls: 0; ProviderStatus: skipped;", logs.Lines[1]);
        Assert.Contains("ProviderStatus: 503;", logs.Lines[2]);
        Assert.All(logs.Lines, line => Assert.Contains("FallbackReason: provider_error", line));
    }

    [Fact]
    public async Task AModelThatKeepsFailingHandsOverToTheSecondCandidate()
    {
        var calls = new ConcurrentQueue<string>();
        using var transport = Provider(calls, (call, path) => path.Contains("synthetic-model:", StringComparison.Ordinal)
            ? Status(HttpStatusCode.BadGateway) : Answer());
        var logs = new FaqTraceLogs();
        await using var host = await Start("guest", transport, llm: Fast, logs: logs);
        host.Settings.State = host.Settings.State with
        {
            // A second key bound to another model of the same provider: the next candidate after the first model.
            Keys = [.. host.Settings.State.Keys, host.Settings.State.Keys[0] with
            {
                Id = Guid.NewGuid(), Model = "synthetic-model-two", Priority = 2, CredentialVersion = Guid.NewGuid()
            }]
        };

        var answer = await Ask(host, "guest", Question);

        Assert.Equal("ai", answer.GetProperty("mode").GetString());
        Assert.Equal(["synthetic-model", "synthetic-model", "synthetic-model-two"], calls.Select(Model));
        Assert.Contains("ProviderStatus: 502,502,ok;", Assert.Single(logs.Lines));
    }

    [Fact]
    public async Task AnAttemptTimeoutIsNamedAndALateReplyDoesNotRewriteIt()
    {
        var calls = new ConcurrentQueue<string>();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        // The provider ignores cancellation and answers only after the attempt deadline passed.
        using var transport = new KnowledgeChatProviderTransport(async (request, _) =>
        {
            calls.Enqueue(request.RequestUri!.AbsolutePath);
            await release.Task;
            return Answer();
        });
        var logs = new FaqTraceLogs();
        await using var host = await Start("guest", transport, llm: Fast with
        {
            AttemptTimeout = TimeSpan.FromMilliseconds(200), AiTimeout = TimeSpan.FromSeconds(1)
        }, logs: logs);

        var answer = await Ask(host, "guest", Question);
        release.SetResult();
        await Task.Delay(100);

        Assert.NotEqual("ai", answer.GetProperty("mode").GetString());
        var line = Assert.Single(logs.Lines);
        Assert.Contains("ProviderStatus: timeout;", line);
        Assert.Contains("FallbackReason: timeout", line);
    }

    [Fact]
    public async Task ANetworkFailureIsNamedAndRetried()
    {
        var calls = new ConcurrentQueue<string>();
        using var transport = new KnowledgeChatProviderTransport((request, _) =>
        {
            calls.Enqueue(request.RequestUri!.AbsolutePath);
            return calls.Count == 1 ? throw new HttpRequestException("synthetic network failure") : Task.FromResult(Answer());
        });
        var logs = new FaqTraceLogs();
        await using var host = await Start("guest", transport, llm: Fast, logs: logs);

        var answer = await Ask(host, "guest", Question);

        Assert.Equal("ai", answer.GetProperty("mode").GetString());
        var line = Assert.Single(logs.Lines);
        Assert.Contains("ProviderStatus: network,ok;", line);
        Assert.DoesNotContain("synthetic network failure", line);
    }

    [Fact]
    public async Task RetryCanBeTurnedOffByConfiguration()
    {
        var calls = new ConcurrentQueue<string>();
        using var transport = Provider(calls, call => call == 1 ? Status(HttpStatusCode.ServiceUnavailable) : Answer());
        await using var host = await Start("guest", transport,
            configuration: new Dictionary<string, string?> { ["Assistant:Faq:Llm:RetryDelayMilliseconds"] = "-1" });

        Assert.Null(host.Services.GetRequiredService<FaqLlmOptions>().RetryDelay);
        await Ask(host, "guest", Question);
        Assert.Single(calls);
    }

    [Fact]
    public async Task InvalidOutputIsNamedWithoutContent()
    {
        var calls = new ConcurrentQueue<string>();
        using var transport = Provider(calls, call => call == 1
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{ not json") }
            : Answer());
        var logs = new FaqTraceLogs();
        await using var host = await Start("guest", transport, llm: Fast, logs: logs);

        await Ask(host, "guest", Question);

        var line = Assert.Single(logs.Lines);
        Assert.Contains("ProviderStatus: invalid;", line);
        Assert.DoesNotContain("not json", line);
        Assert.DoesNotContain(Question, line);
    }

    [Fact]
    public async Task ConfigurationBindsTheResilienceOptions()
    {
        using var transport = Provider(new(), _ => Answer());
        await using var host = await Start("guest", transport, configuration: new Dictionary<string, string?>
        {
            ["Assistant:Faq:Llm:CooldownSeconds"] = "12",
            ["Assistant:Faq:Llm:CooldownAfterFailures"] = "3",
            ["Assistant:Faq:Llm:RetryDelayMilliseconds"] = "500"
        });

        var options = host.Services.GetRequiredService<FaqLlmOptions>();
        var failover = options.Failover(new GuestOptions().TimeoutMilliseconds);
        Assert.Equal(TimeSpan.FromSeconds(12), failover.Cooldown);
        Assert.Equal(3, failover.CooldownAfterFailures);
        Assert.Equal(TimeSpan.FromMilliseconds(500), failover.TransientRetryDelay);
    }

    [Fact]
    public void DefaultsCoolBrieflyAfterTwoFailuresAndRetryAfterOneSecond()
    {
        var failover = new FaqLlmOptions().Failover(new GuestOptions().TimeoutMilliseconds);
        Assert.Equal(TimeSpan.FromSeconds(15), failover.Cooldown);
        Assert.Equal(2, failover.CooldownAfterFailures);
        Assert.Equal(TimeSpan.FromSeconds(1), failover.TransientRetryDelay);
        // The legacy path keeps one failure, a minute, no retry.
        var legacy = new Application.Assistant.Management.ManagedFailoverOptions();
        Assert.Equal((TimeSpan.FromSeconds(60), 1, (TimeSpan?)null), (legacy.Cooldown, legacy.CooldownAfterFailures, legacy.TransientRetryDelay));
    }

    [Theory]
    [InlineData("Assistant:Faq:Llm:CooldownAfterFailures", "0")]
    [InlineData("Assistant:Faq:Llm:CooldownSeconds", "0")]
    [InlineData("Assistant:Faq:Llm:RetryDelayMilliseconds", "6000")]
    [InlineData("Assistant:Faq:Llm:RetryDelayMilliseconds", "-2")]
    public async Task InvalidResilienceOptionsFailAtStartup(string key, string value)
    {
        using var transport = Provider(new(), _ => Answer());
        await Assert.ThrowsAnyAsync<ArgumentException>(async () =>
        {
            await using var host = await Start("guest", transport, configuration: new Dictionary<string, string?> { [key] = value });
        });
    }

    private static string Model(string path) => path[(path.LastIndexOf('/') + 1)..path.IndexOf(':')];

    private static async Task<JsonElement> Ask(KnowledgeChatPipelineHost host, string role, string question)
    {
        if (role == "guest") return await Data(await host.PostGuest(question));
        var conversation = await host.OpenConversation();
        var result = await Data(await host.PostChat(conversation, question, 0));
        Assert.Equal("completed", result.GetProperty("state").GetString());
        return result.GetProperty("answer");
    }

    private static KnowledgeChatProviderTransport Provider(ConcurrentQueue<string> calls, Func<int, HttpResponseMessage> respond) =>
        Provider(calls, (call, _) => respond(call));

    private static KnowledgeChatProviderTransport Provider(ConcurrentQueue<string> calls,
        Func<int, string, HttpResponseMessage> respond) => new((request, _) =>
    {
        var path = request.RequestUri!.AbsolutePath;
        calls.Enqueue(path);
        return Task.FromResult(respond(calls.Count, path));
    });

    private static HttpResponseMessage Status(HttpStatusCode status) => new(status);

    private static HttpResponseMessage Answer() => new(HttpStatusCode.OK)
    {
        Content = JsonContent.Create(new
        {
            candidates = new[] { new { finishReason = "STOP", content = new { role = "model", parts = new[] {
                new { text = JsonSerializer.Serialize(new { kind = "answer", reply = Reply, sourceIds = new[] { "vehicle-guide" } }) } } } } }
        })
    };
}
