using System.Net;
using System.Text.Json;
using SmartParking.IoTService.Application.Assistant.Guest;
using SmartParking.IoTService.Application.Assistant.Knowledge;
using SmartParking.IoTService.Application.Assistant.Management;
using SmartParking.IoTService.Infrastructure.Assistant.Guest;
using SmartParking.IoTService.Infrastructure.Assistant.Knowledge;

namespace SmartParking.IoTService.Tests;

public sealed class KnowledgeChatGeneratorTests
{
    [Theory]
    [InlineData("question", "gemini")]
    [InlineData("revision", "gemini")]
    [InlineData("problem", "gemini")]
    [InlineData("facts", "gemini")]
    [InlineData("question", "openai")]
    [InlineData("revision", "openai")]
    public async Task ProviderBoundaryRejectsPrivateCurrentRepairAndComputedContext(string field, string provider)
    {
        const string privateValue = "11111111-1111-4111-8111-111111111113 51A-123.45 10.123456,105.654321";
        using var transport = new KnowledgeChatProviderTransport((_, _) => throw new InvalidOperationException("Private context must never dispatch."));
        var request = field switch
        {
            "revision" => Request with { Revision = new(privateValue, "Rewrite safely") },
            "problem" => Request with { Revision = new("Safe reply", privateValue) },
            "facts" => Request with { ComputedFacts = [privateValue] },
            _ => Request with { Question = privateValue }
        };
        var adapter = new GuestAnswerFactory(transport).CreateKnowledgeChat(request, new("synthetic", "synthetic", []),
            _ => throw new InvalidOperationException("Unexpected fallback."));
        await Assert.ThrowsAsync<DemoGroundedUnavailableException>(() => adapter.GenerateAsync(provider, "synthetic-model", Secret, "ignored", default));
        Assert.Null(transport.ClientName);
    }

    private const string Secret = "synthetic-provider-key";
    private const string Jwt = "eyJ-synthetic.header.signature";
    private const string AccountId = "ea3680c2-1204-43fd-a5e7-5e6357bb4fb8";
    private static readonly KnowledgeChatRequest Request = new(
        "Đặt chỗ này khi nào?", "vi", "driver", "Use published Knowledge.", "## [common]\n## [driver]",
        [
            new("booking", "publication-version", "Đặt chỗ", "Chọn giờ trên form."),
            new("payments", "publication-version", "Thanh toán", "Xem số tiền trên form."),
            new("support", "publication-version", "Hỗ trợ", "Liên hệ qua Help.")
        ],
        [new("Tôi đặt chỗ ở đâu?", "Mở Search Parking."), new("Sau đó thì sao?", "Chọn bãi.")]);

    [Theory]
    [InlineData("gemini", "gemini-3.1-flash-lite", 1)]
    [InlineData("gemini", "gemini-3.1-flash-lite", 3)]
    [InlineData("openai", "synthetic-model", 1)]
    [InlineData("openai", "synthetic-model", 3)]
    public async Task SendsScopedPayloadAndMapsOneOrThreeSources(string provider, string model, int sourceCount)
    {
        var selected = Request.Articles.Reverse().Take(sourceCount).ToArray();
        var calls = 0;
        using var transport = new KnowledgeChatProviderTransport(async (outgoing, ct) =>
        {
            calls++;
            Assert.Equal(HttpMethod.Post, outgoing.Method);
            var raw = await outgoing.Content!.ReadAsStringAsync(ct);
            Assert.DoesNotContain(Jwt, raw);
            Assert.DoesNotContain(AccountId, raw);
            Assert.DoesNotContain(Secret, raw);
            Assert.DoesNotContain(Secret, outgoing.RequestUri!.AbsoluteUri);
            using var body = JsonDocument.Parse(raw);
            var wire = body.RootElement;
            JsonElement schema;
            string input;
            if (provider == "openai")
            {
                Assert.Equal("https://api.openai.com/v1/responses", outgoing.RequestUri.AbsoluteUri);
                Assert.Equal("Bearer", outgoing.Headers.Authorization?.Scheme);
                Assert.Equal(Secret, outgoing.Headers.Authorization?.Parameter);
                Assert.Equal(model, wire.GetProperty("model").GetString());
                Assert.Equal(Request.Instructions, wire.GetProperty("instructions").GetString());
                Assert.False(wire.GetProperty("store").GetBoolean());
                var format = wire.GetProperty("text").GetProperty("format");
                Assert.Equal("json_schema", format.GetProperty("type").GetString());
                Assert.True(format.GetProperty("strict").GetBoolean());
                schema = format.GetProperty("schema");
                Assert.False(schema.GetProperty("additionalProperties").GetBoolean());
                input = wire.GetProperty("input").GetString()!;
            }
            else
            {
                Assert.Equal($"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent", outgoing.RequestUri.AbsoluteUri);
                Assert.Equal(Secret, Assert.Single(outgoing.Headers.GetValues("x-goog-api-key")));
                Assert.Equal(Request.Instructions, wire.GetProperty("systemInstruction").GetProperty("parts")[0].GetProperty("text").GetString());
                var config = wire.GetProperty("generationConfig");
                Assert.Equal("application/json", config.GetProperty("responseMimeType").GetString());
                Assert.Equal(0, config.GetProperty("temperature").GetInt32());
                schema = config.GetProperty("responseSchema");
                input = wire.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString()!;
            }
            Assert.Equal(new[] { "kind", "reply", "sourceIds" }, Names(schema.GetProperty("properties")));
            Assert.Equal(new[] { "answer", "clarify", "handoff", "limit" }, schema.GetProperty("properties").GetProperty("kind")
                .GetProperty("enum").EnumerateArray().Select(item => item.GetString()));
            Assert.Equal(new[] { "kind", "reply", "sourceIds" }, schema.GetProperty("required").EnumerateArray().Select(item => item.GetString()));
            Assert.DoesNotContain("publication-version", input);
            Assert.Contains("Đặt chỗ này khi nào?", input);
            using var parsed = JsonDocument.Parse(input);
            var payload = parsed.RootElement;
            Assert.Equal(new[] { "question", "answerLanguage", "role", "navigation", "history", "sources" }, Names(payload));
            Assert.Equal(Request.Question, payload.GetProperty("question").GetString());
            Assert.Equal(Request.AnswerLanguage, payload.GetProperty("answerLanguage").GetString());
            Assert.Equal(Request.Role, payload.GetProperty("role").GetString());
            Assert.Equal(Request.Navigation, payload.GetProperty("navigation").GetString());
            Assert.Empty(payload.GetProperty("history").EnumerateArray());
            Assert.All(Request.History, turn => Assert.DoesNotContain(turn.Question, input));
            Assert.Equal(Request.Articles.Count, payload.GetProperty("sources").GetArrayLength());
            foreach (var (article, index) in Request.Articles.Select((article, index) => (article, index)))
            {
                var source = payload.GetProperty("sources")[index];
                Assert.Equal(new[] { "id", "title", "content" }, Names(source));
                Assert.Equal(article.ArticleId, source.GetProperty("id").GetString());
                Assert.Equal(article.Title, source.GetProperty("title").GetString());
                Assert.Equal(article.Excerpt, source.GetProperty("content").GetString());
            }

            return ProviderResponse(provider, JsonSerializer.Serialize(new
            {
                kind = "answer", reply = "Chọn giờ trên form.", sourceIds = selected.Select(source => source.ArticleId)
            }));
        });
        var adapter = Create(transport);
        var answer = await adapter.GenerateAsync(provider, model, Secret, $"Bearer {Jwt} {AccountId}", default);
        Assert.Equal(ProviderTransport.ClientName, transport.ClientName);
        Assert.Equal(1, calls);
        Assert.Equal(provider, answer.Provider);
        Assert.Equal(model, answer.Model);
        Assert.Equal("provider", answer.Mode);
        Assert.Equal("answer", answer.Kind);
        Assert.Equal("Chọn giờ trên form.", answer.Reply);
        Assert.Equal(selected, answer.Sources);
    }

    [Theory]
    [InlineData("""{"kind":"answer","reply":"Use the form.","sourceIds":["unknown"]}""")]
    [InlineData("""{"kind":"answer","reply":"Use the form.","sourceIds":["Booking"]}""")]
    [InlineData("""{"kind":"unknown","reply":"Use the form.","sourceIds":["booking"]}""")]
    [InlineData("""{"kind":"answer","reply":"Use the form.","sourceIds":["booking"]""")]
    [InlineData("""{"kind":"answer","reply":"Use the form.","sourceIds":["business-policies"]}""")]
    [InlineData("""{"kind":"handoff","reply":"Use the form.","sourceIds":["business-policies"]}""")]
    [InlineData("""{"kind":"answer","reply":"Use the form.","sourceIds":["booking","business-policies"]}""")]
    [InlineData("""{"kind":"answer","reply":"Use the form.","sourceIds":["booking","booking"]}""")]
    [InlineData("""{"kind":"answer","reply":"Use the form.","sourceIds":["booking","payments","support","extra"]}""")]
    [InlineData("""{"kind":"answer","reply":"Use the form.","sourceIds":[null]}""")]
    [InlineData("""{"kind":"answer","reply":"Use the form.","sourceIds":"booking"}""")]
    [InlineData("""{"kind":"answer","reply":"Use the form.","sourceIds":["booking"],"extra":true}""")]
    [InlineData("""{"kind":"answer","kind":"answer","reply":"Use the form.","sourceIds":["booking"]}""")]
    [InlineData("""{"kind":"answer","reply":"Use the form."}""")]
    [InlineData("""{"kind":"limit","reply":"   ","sourceIds":[]}""")]
    [InlineData("""{"kind":"limit","reply":"<strong>FAQ</strong>","sourceIds":[]}""")]
    [InlineData("""{"kind":"limit","reply":"<!-- comment -->","sourceIds":[]}""")]
    [InlineData("""{"kind":"limit","reply":"```text\nFAQ\n```","sourceIds":[]}""")]
    [InlineData("""{"kind":"limit","reply":"~~~text\nFAQ\n~~~","sourceIds":[]}""")]
    public async Task RejectsInvalidOutput(string output)
    {
        foreach (var provider in new[] { "gemini", "openai" })
        {
            using var transport = WithReply(provider, output);
            var error = await Assert.ThrowsAsync<DemoGroundedUnavailableException>(() =>
                Create(transport).GenerateAsync(provider, "synthetic-model", Secret, Request.Question, default));
            Assert.Equal(DemoGroundedFailure.InvalidResponse, error.Failure);
        }
    }

    [Theory]
    [InlineData(8000)]
    [InlineData(8001)]
    public async Task EnforcesReplyLengthBoundary(int length)
    {
        const string provider = "gemini";
        using var transport = WithReply(provider, JsonSerializer.Serialize(new
        {
            kind = "answer", reply = new string('x', length), sourceIds = new[] { "booking" }
        }));
        var generation = Create(transport).GenerateAsync(provider, "synthetic-model", Secret, Request.Question, default);
        if (length == 8000)
            Assert.Equal(length, (await generation).Reply.Length);
        else
            Assert.Equal(DemoGroundedFailure.InvalidResponse,
                (await Assert.ThrowsAsync<DemoGroundedUnavailableException>(() => generation)).Failure);
    }

    [Theory]
    [InlineData("answer")]
    [InlineData("clarify")]
    [InlineData("handoff")]
    [InlineData("limit")]
    public async Task AcceptsUncitedKinds(string kind)
    {
        using var transport = WithReply("gemini", JsonSerializer.Serialize(new
        {
            kind, reply = "Check the provided options.", sourceIds = Array.Empty<string>()
        }));
        var result = await Create(transport).GenerateAsync("gemini", "synthetic-model", Secret, Request.Question, default);
        Assert.Equal(kind, result.Kind);
        Assert.Empty(result.Sources);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RejectsOversizeResponseEvenWhenContentLengthUnderstatesIt(bool understatedLength)
    {
        using var transport = new KnowledgeChatProviderTransport((_, _) =>
        {
            var content = new StreamContent(new MemoryStream(new byte[128 * 1024 + 1]));
            if (understatedLength) content.Headers.ContentLength = 1;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        });
        var error = await Assert.ThrowsAsync<DemoGroundedUnavailableException>(() =>
            Create(transport).GenerateAsync("gemini", "synthetic-model", Secret, Request.Question, default));
        Assert.Equal(DemoGroundedFailure.ResponseTooLarge, error.Failure);
    }

    [Theory]
    [InlineData("gemini", """{"candidates":[{"finishReason":"MAX_TOKENS"}]}""")]
    [InlineData("gemini", """{"candidates":[]}""")]
    [InlineData("openai", """{"status":"incomplete","output":[]}""")]
    [InlineData("openai", """{"status":"completed","output":[{"type":"message","role":"assistant","content":[{"type":"refusal"}]}]}""")]
    public async Task RejectsMissingOrIncompleteProviderOutput(string provider, string envelope)
    {
        using var transport = new KnowledgeChatProviderTransport((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(envelope) }));
        var error = await Assert.ThrowsAsync<DemoGroundedUnavailableException>(() =>
            Create(transport).GenerateAsync(provider, "synthetic-model", Secret, Request.Question, default));
        Assert.Equal(DemoGroundedFailure.InvalidResponse, error.Failure);
    }

    [Fact]
    public async Task ProviderRejectionPreservesStatusWithoutReadingErrorBody()
    {
        using var transport = new KnowledgeChatProviderTransport((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) { Content = new StringContent(Secret) }));
        var error = await Assert.ThrowsAsync<DemoGroundedUnavailableException>(() =>
            Create(transport).GenerateAsync("openai", "synthetic-model", Secret, Request.Question, default));
        Assert.Equal(DemoGroundedFailure.ProviderRejected, error.Failure);
        Assert.Equal(503, error.ProviderStatus);
        Assert.DoesNotContain(Secret, error.ToString());
    }

    [Fact]
    public async Task CallerCancellationPropagatesThroughTheTransport()
    {
        using var cancellation = new CancellationTokenSource();
        using var transport = new KnowledgeChatProviderTransport(async (_, ct) =>
        {
            cancellation.Cancel();
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            throw new InvalidOperationException("Transport was not cancelled.");
        });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Create(transport).GenerateAsync("gemini", "synthetic-model", Secret, Request.Question, cancellation.Token));
    }

    [Fact]
    public async Task KnowledgeModeCallsTheLegacyFallbackWithTheSameToken()
    {
        using var cancellation = new CancellationTokenSource();
        using var transport = new KnowledgeChatProviderTransport((_, _) => throw new InvalidOperationException("Unexpected network call."));
        var expected = new GroundedReply("Legacy answer.", [], null, null, "knowledge");
        var calls = 0;
        var adapter = new GuestAnswerFactory(transport).CreateKnowledgeChat(Request, new("version", "fingerprint", []), ct =>
        {
            Assert.Equal(cancellation.Token, ct);
            calls++;
            return Task.FromResult(expected);
        });
        Assert.Same(expected, await adapter.KnowledgeAsync("Ignored message", cancellation.Token));
        Assert.Equal(1, calls);
        Assert.Null(transport.ClientName);
    }

    private static IManagedAnswerProvider Create(KnowledgeChatProviderTransport transport) =>
        new GuestAnswerFactory(transport).CreateKnowledgeChat(Request, new("publication-version", AccountId, []),
            _ => throw new InvalidOperationException("Unexpected legacy fallback call."));

    private static string[] Names(JsonElement obj) => obj.EnumerateObject().Select(property => property.Name).ToArray();

    private static KnowledgeChatProviderTransport WithReply(string provider, string output) =>
        new((_, _) => Task.FromResult(ProviderResponse(provider, output)));

    private static HttpResponseMessage ProviderResponse(string provider, string text)
    {
        var body = provider == "openai"
            ? JsonSerializer.Serialize(new { status = "completed", output = new[] {
                new { type = "message", role = "assistant", content = new[] { new { type = "output_text", text } } } } })
            : JsonSerializer.Serialize(new { candidates = new[] {
                new { finishReason = "STOP", content = new { role = "model", parts = new[] { new { text } } } } } });
        return new(HttpStatusCode.OK) { Content = new StringContent(body) };
    }
}
