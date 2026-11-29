using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.IdentityModel.Tokens;
using SmartParking.IoTService.Application.Assistant.Chat;
using static SmartParking.IoTService.Tests.KnowledgeChatPipelineHost;

namespace SmartParking.IoTService.Tests;

public sealed class KnowledgeChatPipelineTests
{
    private const string VehicleQuestion = "Which vehicle types does SmartPark support?";
    private const string ProviderReply = "Synthetic guidance based on the published articles.";
    private static readonly string[] SourceIds = ["vehicle-guide", "booking-guide", "discovery-guide"];
    private static readonly TimeSpan TestDeadline = TimeSpan.FromSeconds(10);

    [Theory]
    [InlineData("guest", "Find parking")]
    [InlineData("driver", "Current booking")]
    [InlineData("owner", "Pricing and Deposit")]
    [InlineData("admin", "AI providers")]
    public async Task LlmSendsOriginalQuestionAndOnlyCurrentRoleNavigationAndReturnsThreeSources(string role, string screen)
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var transport = Provider(calls);
        await using var host = await Start(role, transport);
        const string question = "Please answer in English: Which vehicle types does SmartPark support?";
        var answer = await Ask(host, role, question);

        var payload = Assert.Single(calls);
        Assert.Equal(question, payload.GetProperty("question").GetString());
        Assert.Equal(role, payload.GetProperty("role").GetString());
        Assert.Equal("en", payload.GetProperty("answerLanguage").GetString());
        var navigation = payload.GetProperty("navigation").GetString()!;
        Assert.Equal(new[] { "common", role }, Regex.Matches(navigation, @"(?m)^## \[([^\]]+)\]")
            .Select(match => match.Groups[1].Value));
        Assert.Contains("Chat không thực hiện thao tác ghi", navigation);
        Assert.Contains(screen, navigation);
        Assert.Empty(payload.GetProperty("history").EnumerateArray());
        Assert.Equal(host.Knowledge.Articles.Select(article => article.Id),
            payload.GetProperty("sources").EnumerateArray().Select(source => source.GetProperty("id").GetString()));

        Assert.Equal("ai", answer.GetProperty("mode").GetString());
        Assert.Equal("answered", answer.GetProperty("outcome").GetString());
        Assert.Equal(ProviderReply, answer.GetProperty("content").GetString());
        var sources = answer.GetProperty("sources").EnumerateArray().ToArray();
        Assert.Equal(SourceIds, sources.Select(ArticleId));
        Assert.All(sources, source =>
        {
            Assert.Equal(host.Knowledge.Version, source.GetProperty("version").GetString());
            Assert.False(string.IsNullOrWhiteSpace(source.GetProperty("excerpt").GetString()));
        });
    }

    [Fact]
    public async Task GuestFollowupRemainsStatelessAcrossRequests()
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var transport = Provider(calls);
        await using var host = await Start("guest", transport);
        await Data(await host.PostGuest(VehicleQuestion));
        const string followup = "And what about bicycles?";
        var answer = await Data(await host.PostGuest(followup));

        Assert.Equal("ai", answer.GetProperty("mode").GetString());
        Assert.Equal(2, calls.Count);
        Assert.All(calls, payload =>
        {
            Assert.Empty(payload.GetProperty("history").EnumerateArray());
            Assert.DoesNotContain("guest-client-history-marker", payload.GetRawText());
        });
        var second = calls.Last();
        Assert.Equal(followup, second.GetProperty("question").GetString());
        Assert.DoesNotContain(VehicleQuestion, second.GetRawText());
        Assert.DoesNotContain(ProviderReply, second.GetRawText());
    }

    [Fact]
    public async Task DriverFollowupSendsLatestSixCompletedTurnsInChronologicalOrder()
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var transport = Provider(calls);
        await using var host = await Start("driver", transport);
        var conversation = await host.OpenConversation();
        var questions = Enumerable.Range(1, 8).Select(turn => $"What vehicle types does SmartPark support? Turn {turn}.").ToArray();
        long revision = 0;
        foreach (var question in questions)
        {
            var result = await Data(await host.PostChat(conversation, question, revision));
            Assert.Equal("completed", result.GetProperty("state").GetString());
            Assert.Equal("ai", result.GetProperty("answer").GetProperty("mode").GetString());
            revision = result.GetProperty("revision").GetInt64();
        }

        const string followup = "Does the answer depend on which parking lot I choose?";
        await Data(await host.PostChat(conversation, followup, revision));

        Assert.Equal(9, calls.Count);
        var last = calls.Last();
        Assert.Equal(followup, last.GetProperty("question").GetString());
        var history = last.GetProperty("history").EnumerateArray().ToArray();
        Assert.Equal(questions[^6..], history.Select(turn => turn.GetProperty("question").GetString()));
        Assert.All(history, turn => Assert.Equal(ProviderReply, turn.GetProperty("answer").GetString()));
    }

    [Fact]
    public async Task DriverHistoryIsBoundedAndFiltersPreviouslyStoredSecrets()
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var transport = Provider(calls);
        await using var host = await Start("driver", transport);
        var conversation = await host.OpenConversation();
        const string sensitiveQuestion = "My password is synthetic-legacy-secret.";
        const string sensitiveAnswer = "My OTP is 482913.";
        var safeAnswer = new ChatMessage(Guid.NewGuid(), 2, "assistant", new string('a', 3900),
            DateTimeOffset.UtcNow, Guid.NewGuid(), "answered", [], [], "knowledge", []);
        var turns = Enumerable.Range(0, 7).Select(index => new ContextTurn(
            $"Saved question {index}.", safeAnswer)).ToArray();
        turns[1] = new ContextTurn(sensitiveQuestion, safeAnswer);
        turns[2] = new ContextTurn(turns[2].Question, safeAnswer with { Content = sensitiveAnswer });
        host.ChatStore.ContextOverride = turns; // Store context is newest first.

        await Data(await host.PostChat(conversation, VehicleQuestion, 0));

        var payload = Assert.Single(calls);
        var history = payload.GetProperty("history").EnumerateArray().ToArray();
        Assert.Equal(new[] { turns[4].Question, turns[3].Question, turns[0].Question },
            history.Select(turn => turn.GetProperty("question").GetString()));
        Assert.InRange(history.Sum(turn =>
            turn.GetProperty("question").GetString()!.Length + turn.GetProperty("answer").GetString()!.Length), 1, 12000);
        Assert.DoesNotContain("synthetic-legacy-secret", payload.GetRawText());
        Assert.DoesNotContain("482913", payload.GetRawText());
    }

    [Theory]
    [InlineData("guest", "unavailable")]
    [InlineData("driver", "unavailable")]
    [InlineData("guest", "timeout")]
    [InlineData("driver", "timeout")]
    [InlineData("guest", "malformed")]
    [InlineData("driver", "malformed")]
    public async Task ProviderFailureGetsTheBusyFallbackAndInvalidOutputThePublishedArticle(string role, string failure)
    {
        var calls = new ConcurrentQueue<JsonElement>();
        var timedOut = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var transport = Provider(calls, async ct =>
        {
            if (failure == "unavailable") return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
            if (failure == "malformed") return GeminiResponse("{ this is invalid JSON");
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, ct);
                throw new InvalidOperationException("The simulated timeout must cancel provider transport.");
            }
            finally
            {
                if (ct.IsCancellationRequested) timedOut.TrySetResult();
            }
        });
        await using var host = await Start(role, transport,
            attemptTimeout: failure == "timeout" ? TimeSpan.FromSeconds(1) : null);

        var answer = await Ask(host, role, VehicleQuestion);
        // SPARK-273 TJ: an unavailable or slow provider gets the role fallback with a busy note, not the legacy
        // retrieval; invalid output still falls back to the published article.
        if (failure == "malformed") AssertKnowledge(host, answer);
        else
        {
            Assert.Equal("system", answer.GetProperty("mode").GetString());
            Assert.Empty(answer.GetProperty("sources").EnumerateArray());
            Assert.Contains("temporarily busy", answer.GetProperty("content").GetString());
        }

        // SPARK-273 TJ: a 503 is retried once on the same candidate; a timeout or invalid output is not.
        Assert.Equal(failure == "unavailable" ? 2 : 1, calls.Count);
        if (failure == "timeout") await timedOut.Task.WaitAsync(TestDeadline);
    }

    [Theory]
    [InlineData("guest")]
    [InlineData("driver")]
    public async Task ProviderClaimingItCancelledAReservationIsReplacedByFallback(string role)
    {
        var calls = new ConcurrentQueue<JsonElement>();
        const string fabricatedReply = "Mình đã hủy giúp bạn.";
        using var transport = Provider(calls, _ => Task.FromResult(ModelAnswer(fabricatedReply)));
        await using var host = await Start(role, transport);

        var answer = await Ask(host, role, VehicleQuestion);

        Assert.Single(calls);
        AssertKnowledge(host, answer);
        Assert.DoesNotContain(fabricatedReply, answer.GetProperty("content").GetString());
    }

    [Theory]
    [InlineData("guest")]
    [InlineData("driver")]
    public async Task SensitiveInputReturnsLocalClarificationWithoutDispatch(string role)
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var transport = Provider(calls);
        await using var host = await Start(role, transport);
        const string otp = "482913";

        var answer = await Ask(host, role, $"My OTP is {otp}. Can I use SmartPark?");

        Assert.Equal("system", answer.GetProperty("mode").GetString());
        Assert.Equal("clarification", answer.GetProperty("outcome").GetString());
        var content = answer.GetProperty("content").GetString()!;
        Assert.Contains("secrets", content);
        Assert.DoesNotContain(otp, content);
        Assert.Empty(calls);
    }

    // SPARK-273 TL (TK-07): words between "OTP" and the code no longer reach the provider on Guest or Chat.
    [Theory]
    [InlineData("guest")]
    [InlineData("driver")]
    public async Task OtpWithWordsBeforeTheCodeStaysLocal(string role)
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var transport = Provider(calls);
        await using var host = await Start(role, transport);

        var answer = await Ask(host, role, "Mã OTP của tôi là 123456");

        Assert.Equal("system", answer.GetProperty("mode").GetString());
        Assert.Equal("clarification", answer.GetProperty("outcome").GetString());
        Assert.DoesNotContain("123456", answer.GetProperty("content").GetString()!);
        Assert.Empty(calls);
    }

    [Fact]
    public async Task DriverOwnReadUsesTheAuthenticatedAccountAndBypassesProvider()
    {
        var calls = new ConcurrentQueue<JsonElement>();
        var ownerAccounts = new ConcurrentQueue<Guid>();
        var vehicle = Guid.NewGuid();
        using var transport = Provider(calls);
        using var ownerRead = new KnowledgeChatProviderTransport((request, _) =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal("https://synthetic-user.invalid/api/vehicles", request.RequestUri!.GetLeftPart(UriPartial.Path));
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            var jwtPayload = request.Headers.Authorization!.Parameter!.Split('.')[1];
            using var claims = JsonDocument.Parse(Base64UrlEncoder.DecodeBytes(jwtPayload));
            ownerAccounts.Enqueue(claims.RootElement.GetProperty("account_id").GetGuid());
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new
                {
                    success = true,
                    data = new[] { new { id = vehicle, vehicleType = "CAR", rawPlate = "SYNTHETIC-PLATE" } }
                })
            });
        });
        await using var host = await Start("driver", transport, ownerRead: ownerRead);

        var answer = await Ask(host, "driver", "Show my saved vehicles.");

        Assert.Equal("answered", answer.GetProperty("outcome").GetString());
        var card = Assert.Single(answer.GetProperty("cards").EnumerateArray());
        var item = Assert.Single(card.GetProperty("items").EnumerateArray());
        Assert.Equal(vehicle, item.GetProperty("id").GetGuid());
        Assert.Equal(host.Account, Assert.Single(ownerAccounts));
        Assert.Empty(calls);
    }

    [Fact]
    public async Task OperatorCannotCreateOrSendConversationMessages()
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var transport = Provider(calls);
        await using var host = await Start("operator", transport);

        using var create = await host.PostConversation();
        using var send = await host.PostChat(Guid.NewGuid(), VehicleQuestion, 0);

        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, send.StatusCode);
        Assert.Empty(calls);
    }

    [Theory]
    [InlineData("guest")]
    [InlineData("driver")]
    public async Task TurningOffSystemChatbotWhileProviderIsInFlightDoesNotDeliverAnswer(string role)
    {
        var calls = new ConcurrentQueue<JsonElement>();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var transport = Provider(calls, async ct =>
        {
            entered.TrySetResult();
            await release.Task.WaitAsync(ct);
            return ModelAnswer(ProviderReply);
        });
        await using var host = await Start(role, transport);
        var guest = role == "guest";
        var conversation = guest ? Guid.Empty : await host.OpenConversation();
        var request = Guid.NewGuid();
        var pending = guest ? host.PostGuest(VehicleQuestion) : host.PostChat(conversation, VehicleQuestion, 0, request);
        try
        {
            await entered.Task.WaitAsync(TestDeadline);
            host.Settings.State = host.Settings.State with { Enabled = false, Revision = host.Settings.State.Revision + 1 };
        }
        finally
        {
            release.TrySetResult();
        }

        using var response = await pending.WaitAsync(TestDeadline);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("ASSISTANT_DISABLED", document.RootElement.GetProperty("code").GetString());
        Assert.DoesNotContain(ProviderReply, document.RootElement.GetRawText());
        Assert.Single(calls);
        if (guest) return;

        var route = $"{Conversations}/{conversation}";
        var saved = await Data(await host.Get($"{route}/requests/{request}"));
        Assert.Equal("cancelled", saved.GetProperty("state").GetString());
        Assert.Equal(JsonValueKind.Null, saved.GetProperty("answer").ValueKind);
        var transcript = await Data(await host.Get($"{route}/messages"));
        var userMessage = Assert.Single(transcript.GetProperty("items").EnumerateArray());
        Assert.Equal("user", userMessage.GetProperty("role").GetString());
        Assert.Equal(VehicleQuestion, userMessage.GetProperty("content").GetString());
    }

    [Theory]
    [InlineData("guest")]
    [InlineData("driver")]
    public async Task ExplicitLegacyPreservesTheDefaultKnowledgeAnswer(string role)
    {
        var baselineCalls = new ConcurrentQueue<JsonElement>();
        var legacyCalls = new ConcurrentQueue<JsonElement>();
        using var baselineTransport = Provider(baselineCalls);
        using var legacyTransport = Provider(legacyCalls);
        await using var baseline = await Start(role, baselineTransport, pipeline: null);
        await using var legacy = await Start(role, legacyTransport, pipeline: "legacy");

        var defaultAnswer = await Ask(baseline, role, VehicleQuestion);
        var legacyAnswer = await Ask(legacy, role, VehicleQuestion);

        AssertKnowledge(baseline, defaultAnswer);
        AssertKnowledge(legacy, legacyAnswer);
        foreach (var field in new[] { "mode", "outcome", "content", "sources", "cards", "actions" })
            Assert.True(JsonElement.DeepEquals(defaultAnswer.GetProperty(field), legacyAnswer.GetProperty(field)), field);
        Assert.Empty(baselineCalls);
        Assert.Empty(legacyCalls);
    }

    private static async Task<JsonElement> Ask(KnowledgeChatPipelineHost host, string role, string question)
    {
        if (role == "guest") return await Data(await host.PostGuest(question));
        var conversation = await host.OpenConversation();
        var result = await Data(await host.PostChat(conversation, question, 0));
        Assert.Equal("completed", result.GetProperty("state").GetString());
        return result.GetProperty("answer");
    }

    private static void AssertKnowledge(KnowledgeChatPipelineHost host, JsonElement answer)
    {
        Assert.Equal("knowledge", answer.GetProperty("mode").GetString());
        Assert.Equal("answered", answer.GetProperty("outcome").GetString());
        var source = Assert.Single(answer.GetProperty("sources").EnumerateArray());
        Assert.Equal("vehicle-guide", ArticleId(source));
        Assert.Equal(host.Knowledge.Version, source.GetProperty("version").GetString());
        Assert.Equal(host.Knowledge.Articles.Single(article => article.Id == "vehicle-guide").En,
            answer.GetProperty("content").GetString());
    }

    private static string? ArticleId(JsonElement source) => source.GetProperty("articleId").GetString();

    private static KnowledgeChatProviderTransport Provider(ConcurrentQueue<JsonElement> calls,
        Func<CancellationToken, Task<HttpResponseMessage>>? respond = null) => new(async (request, ct) =>
    {
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("generativelanguage.googleapis.com", request.RequestUri!.Host);
        using var wire = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
        var root = wire.RootElement;
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("systemInstruction").GetProperty("parts")[0].GetProperty("text").GetString()));
        Assert.Equal("application/json", root.GetProperty("generationConfig").GetProperty("responseMimeType").GetString());
        using var input = JsonDocument.Parse(root.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString()!);
        calls.Enqueue(input.RootElement.Clone());
        return respond is null ? ModelAnswer(ProviderReply) : await respond(ct);
    });

    private static HttpResponseMessage ModelAnswer(string reply) =>
        GeminiResponse(JsonSerializer.Serialize(new { kind = "answer", reply, sourceIds = SourceIds }));

    private static HttpResponseMessage GeminiResponse(string text) => new(HttpStatusCode.OK)
    {
        Content = JsonContent.Create(new
        {
            candidates = new[] { new { finishReason = "STOP", content = new { role = "model", parts = new[] { new { text } } } } }
        })
    };
}
