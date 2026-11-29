using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using SmartParking.IoTService.Application.Assistant.Knowledge;
using static SmartParking.IoTService.Tests.KnowledgeChatPipelineHost;

namespace SmartParking.IoTService.Tests;

// SPARK-273 TH: one rewrite after a screen/citation rejection, and one content-free log line per request.
public sealed class KnowledgeChatRepairTests
{
    private const string VehicleQuestion = "Which vehicle types does SmartPark support?";
    private const string TraceCategory = "SmartParking.IoTService.Application.Assistant.Knowledge.FaqRequestTrace";
    private const string DriverWrong = "Open Gate Check-Out to review the reservation terms.";
    private const string DriverRight = "Open Booking → Current booking to review the reservation terms.";

    [Fact]
    public async Task WrongScreenReplyIsRewrittenOnceAndTheRewriteIsDelivered()
    {
        var bodies = new ConcurrentQueue<string>();
        using var transport = Provider(bodies, ("answer", DriverWrong, ["vehicle-guide"]), ("answer", DriverRight, ["vehicle-guide"]));
        var logs = new CapturedLogs();
        await using var host = await Start("driver", transport, logs: logs);

        var answer = await Ask(host, "driver", VehicleQuestion);

        Assert.Equal("ai", answer.GetProperty("mode").GetString());
        Assert.Equal(DriverRight, answer.GetProperty("content").GetString());
        var sent = bodies.ToArray();
        Assert.Equal(2, sent.Length);
        // The first request is the unchanged payload; only the rewrite carries the revision request.
        Assert.DoesNotContain("revision", sent[0], StringComparison.OrdinalIgnoreCase);
        Assert.Contains("revisionRequest", sent[1]);
        Assert.Contains("rejectedReply", sent[1]);
        Assert.Contains("Gate Check-Out", sent[1]);
        Assert.Contains("not in the Navigation for this role", sent[1]);
        var line = Assert.Single(logs.Lines(TraceCategory));
        Assert.Contains("RepairTrigger: wrong_screen", line);
        Assert.Contains("Repair: accepted", line);
        Assert.Contains("FallbackReason: none", line);
        Assert.Contains("ProviderCalls: 2", line);
    }

    [Fact]
    public async Task UncitedReplyIsRewrittenWithCitations()
    {
        var bodies = new ConcurrentQueue<string>();
        using var transport = Provider(bodies, ("answer", "SmartPark supports cars and motorbikes.", []),
            ("answer", "SmartPark supports cars and motorbikes.", ["vehicle-guide"]));
        await using var host = await Start("guest", transport);

        var answer = await Ask(host, "guest", VehicleQuestion);

        Assert.Equal(2, bodies.Count);
        Assert.Contains("cited no Knowledge article", bodies.ToArray()[1]);
        Assert.Equal("ai", answer.GetProperty("mode").GetString());
        Assert.Equal("answered", answer.GetProperty("outcome").GetString());
    }

    [Fact]
    public async Task RewriteThatIsStillRejectedFallsBack()
    {
        var bodies = new ConcurrentQueue<string>();
        using var transport = Provider(bodies, ("answer", DriverWrong, ["vehicle-guide"]),
            ("answer", "Contact the facility through Lot Status & 3D Map.", ["vehicle-guide"]));
        var logs = new CapturedLogs();
        await using var host = await Start("driver", transport, logs: logs);

        var answer = await Ask(host, "driver", VehicleQuestion);

        Assert.Equal(2, bodies.Count);
        Assert.Equal("knowledge", answer.GetProperty("mode").GetString());
        var line = Assert.Single(logs.Lines(TraceCategory));
        Assert.Contains("Repair: rejected", line);
        Assert.Contains("FallbackReason: wrong_screen", line);
    }

    [Fact]
    public async Task ClaimedActionIsNeverRewritten()
    {
        var bodies = new ConcurrentQueue<string>();
        using var transport = Provider(bodies, ("answer", "I have cancelled your booking.", ["vehicle-guide"]),
            ("answer", DriverRight, ["vehicle-guide"]));
        var logs = new CapturedLogs();
        await using var host = await Start("driver", transport, logs: logs);

        var answer = await Ask(host, "driver", VehicleQuestion);

        Assert.Single(bodies);
        Assert.Equal("knowledge", answer.GetProperty("mode").GetString());
        var line = Assert.Single(logs.Lines(TraceCategory));
        Assert.Contains("FallbackReason: unsafe_reply", line);
        Assert.Contains("Repair: none", line);
    }

    [Fact]
    public async Task RewriteIsSkippedWhenTheAiBudgetIsSpent()
    {
        var bodies = new ConcurrentQueue<string>();
        using var transport = Provider(bodies, ("answer", DriverWrong, ["vehicle-guide"]), ("answer", DriverRight, ["vehicle-guide"]));
        var logs = new CapturedLogs();
        // Less than the two seconds a rewrite needs is left once the first reply returns.
        await using var host = await Start("driver", transport, llm: new FaqLlmOptions { AiTimeout = TimeSpan.FromSeconds(1.5) },
            logs: logs);

        var answer = await Ask(host, "driver", VehicleQuestion);

        Assert.Single(bodies);
        Assert.Equal("knowledge", answer.GetProperty("mode").GetString());
        var line = Assert.Single(logs.Lines(TraceCategory));
        Assert.Contains("Repair: skipped", line);
        Assert.Contains("FallbackReason: wrong_screen", line);
    }

    // Review R1 M1: running out of a shortened rewrite deadline must not cool the model for later requests.
    [Fact]
    public async Task RewriteThatTimesOutFallsBackInsideTheBudgetWithoutCoolingTheModel()
    {
        var bodies = new ConcurrentQueue<string>();
        using var transport = new KnowledgeChatProviderTransport(async (request, ct) =>
        {
            bodies.Enqueue(await request.Content!.ReadAsStringAsync(ct));
            var call = bodies.Count;
            if (call == 2) await Task.Delay(Timeout.Infinite, ct);
            return call == 1 ? Reply("answer", "Open Pass Marketplace to compare vehicle types.", ["vehicle-guide"]) : Reply("answer", "SmartPark supports cars and motorbikes.", ["vehicle-guide"]);
        });
        var logs = new CapturedLogs();
        await using var host = await Start("guest", transport,
            llm: new FaqLlmOptions { AiTimeout = TimeSpan.FromSeconds(3), AttemptTimeout = TimeSpan.FromSeconds(3) }, logs: logs);

        var started = System.Diagnostics.Stopwatch.StartNew();
        var answer = await Ask(host, "guest", VehicleQuestion);
        var elapsed = started.Elapsed;

        Assert.Equal(2, bodies.Count);
        // SPARK-273 TJ: a timed-out rewrite ends in the busy fallback, not the legacy retrieval.
        Assert.Equal("system", answer.GetProperty("mode").GetString());
        // AiTimeout is 3 s; the rewrite stops inside it and the fallback follows promptly.
        Assert.InRange(elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(5));
        var line = Assert.Single(logs.Lines(TraceCategory));
        Assert.Contains("Repair: failed", line);
        Assert.Contains("FallbackReason: timeout", line);

        var next = await Ask(host, "guest", VehicleQuestion);

        Assert.Equal(3, bodies.Count);
        Assert.Equal("ai", next.GetProperty("mode").GetString());
    }

    [Fact]
    public async Task RejectedGuestRequestStillLogsOneLine()
    {
        var bodies = new ConcurrentQueue<string>();
        using var transport = Provider(bodies, ("answer", DriverRight, ["vehicle-guide"]));
        var logs = new CapturedLogs();
        await using var host = await Start("guest", transport, logs: logs);

        using var response = await host.PostGuest("   ");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var line = Assert.Single(logs.Lines(TraceCategory));
        Assert.Contains("Outcome: VALIDATION_FAILED", line);
        Assert.Contains("ProviderCalls: 0", line);
    }

    [Fact]
    public async Task ChatReplayOfTheSameMessageAddsNoLine()
    {
        var bodies = new ConcurrentQueue<string>();
        using var transport = Provider(bodies, ("answer", DriverRight, ["vehicle-guide"]));
        var logs = new CapturedLogs();
        await using var host = await Start("driver", transport, logs: logs);
        var conversation = await host.OpenConversation();
        var message = Guid.NewGuid();

        await Data(await host.PostChat(conversation, VehicleQuestion, 0, message));
        await Data(await host.PostChat(conversation, VehicleQuestion, 0, message));

        Assert.Single(bodies);
        Assert.Single(logs.Lines(TraceCategory));
    }

    [Theory]
    [InlineData("guest", "llm")]
    [InlineData("driver", "llm")]
    [InlineData("owner", "llm")]
    [InlineData("guest", "legacy")]
    [InlineData("admin", "legacy")]
    public async Task EachRequestLogsOneLineWithoutQuestionReplyOrAccount(string role, string pipeline)
    {
        const string marker = "Quokkaflute";
        var reply = $"SmartPark supports cars and motorbikes. {marker}";
        var bodies = new ConcurrentQueue<string>();
        using var transport = Provider(bodies, ("answer", reply, ["vehicle-guide"]));
        var logs = new CapturedLogs();
        await using var host = await Start(role, transport, pipeline: pipeline, logs: logs);

        var answer = await Ask(host, role, $"Which vehicle types does SmartPark support for {marker}?");

        var line = Assert.Single(logs.Lines(TraceCategory));
        Assert.Contains($"Pipeline: {pipeline}", line);
        Assert.Contains($"Role: {role}", line);
        Assert.Contains($"Mode: {answer.GetProperty("mode").GetString()}", line);
        Assert.Contains($"Outcome: {answer.GetProperty("outcome").GetString()}", line);
        Assert.Matches(@"LatencyMs: \d+", line);
        Assert.Matches(@"ProviderCalls: \d+", line);
        if (pipeline == "llm")
        {
            Assert.Contains("SourceIds: vehicle-guide", line);
            Assert.Contains("Kind: answer", line);
            Assert.Contains("ProviderCalls: 1", line);
        }
        // No log line of any category carries the question, the reply or the account.
        foreach (var entry in logs.All)
        {
            Assert.DoesNotContain(marker, entry, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(host.Account.ToString(), entry, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("vehicle types", entry, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task ProviderFailureIsLoggedAsTheFallbackReason()
    {
        using var transport = new KnowledgeChatProviderTransport((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));
        var logs = new CapturedLogs();
        await using var host = await Start("guest", transport, logs: logs);

        var answer = await Ask(host, "guest", VehicleQuestion);

        Assert.Equal("system", answer.GetProperty("mode").GetString());
        var line = Assert.Single(logs.Lines(TraceCategory));
        Assert.Contains("FallbackReason: provider_error", line);
        Assert.Contains("Kind: none", line);
    }

    [Fact]
    public async Task MissingCandidatesAreLoggedWithoutProviderCalls()
    {
        var bodies = new ConcurrentQueue<string>();
        using var transport = Provider(bodies, ("answer", DriverRight, ["vehicle-guide"]));
        var logs = new CapturedLogs();
        await using var host = await Start("guest", transport, logs: logs);
        host.Settings.State = host.Settings.State with { Providers = [], Keys = [] };

        await Ask(host, "guest", VehicleQuestion);

        Assert.Empty(bodies);
        var line = Assert.Single(logs.Lines(TraceCategory));
        Assert.Contains("FallbackReason: no_candidates", line);
        Assert.Contains("ProviderCalls: 0", line);
    }

    private static async Task<JsonElement> Ask(KnowledgeChatPipelineHost host, string role, string question)
    {
        if (role == "guest") return await Data(await host.PostGuest(question));
        var conversation = await host.OpenConversation();
        var result = await Data(await host.PostChat(conversation, question, 0));
        Assert.Equal("completed", result.GetProperty("state").GetString());
        return result.GetProperty("answer");
    }

    // Each call returns the next scripted reply; the last one repeats.
    private static KnowledgeChatProviderTransport Provider(ConcurrentQueue<string> bodies,
        params (string Kind, string Reply, string[] SourceIds)[] replies) => new(async (request, ct) =>
    {
        bodies.Enqueue(await request.Content!.ReadAsStringAsync(ct));
        var (kind, reply, sourceIds) = replies[Math.Min(bodies.Count, replies.Length) - 1];
        return Reply(kind, reply, sourceIds);
    });

    private static HttpResponseMessage Reply(string kind, string reply, string[] sourceIds)
    {
        var text = JsonSerializer.Serialize(new { kind, reply, sourceIds });
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new
            {
                candidates = new[] { new { finishReason = "STOP", content = new { role = "model", parts = new[] { new { text } } } } }
            })
        };
    }
}
