using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using SmartParking.IoTService.Application.Assistant.Chat;
using static SmartParking.IoTService.Tests.KnowledgeChatPipelineHost;

namespace SmartParking.IoTService.Tests;

public sealed class AssistantPrivacyBoundaryTests
{
    private const string Faq = "Which vehicle types does SmartPark support?";
    private const string PrivateId = "11111111-1111-4111-8111-111111111113";

    [Theory]
    [InlineData("guest", "llm")]
    [InlineData("driver", "llm")]
    [InlineData("guest", "legacy")]
    [InlineData("driver", "legacy")]
    public async Task P07CurrentPrivateInputNeverDispatchesOrLeaksIntoLogs(string role, string pipeline)
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var transport = Provider(calls);
        using var logs = new AssistantPrivacyLogs();
        var values = new[] { PrivateId, "51A-123.45", "10.123456,105.654321", "10,105", "password=synthetic-only-secret", "order: SYNTHETIC-82941", "sessionId=SYNTHETIC-81942", "session: SYNTHETIC-ALPHA", "mã đơn SYNTHETIC-ALPHA", "30A-1234", "51A - 12345", "51 A - 12 345", "session SYNTHETIC-ALPHA", "order code SYNTHETIC", "secret=synthetic-only-secret", "client_secret=synthetic-only-secret", "secret is synthetic-only-secret", "client secret là synthetic-only-secret", "private key is synthetic-only-secret" };
        foreach (var group in values.Chunk(8))
        {
            await using var host = await Start(role, transport, pipeline, logs: logs);
            foreach (var value in group)
            {
            var question = Faq + " " + value;
            var answer = await Ask(host, role, question);
            Assert.Equal("clarification", answer.GetProperty("outcome").GetString());
            Assert.DoesNotContain(value, answer.GetRawText());
            Assert.DoesNotContain(logs.Lines, line => line.Contains(value, StringComparison.Ordinal) || line.Contains(question, StringComparison.Ordinal));
        }
        }
        Assert.Empty(calls);
        Assert.Contains(logs.Lines, line => line.Contains("Assistant FAQ request."));
    }

    [Theory]
    [InlineData("reservation details " + PrivateId, "llm")]
    [InlineData("find parking car near 10.123456,105.654321", "llm")]
    [InlineData("my vehicles", "llm")]
    [InlineData("reservation details " + PrivateId, "legacy")]
    public async Task P06AuthorizedReadsThenFaqHaveNoProviderHistoryOrPrivateFacts(string read, string pipeline)
    {
        var calls = new ConcurrentQueue<JsonElement>();
        var ownerCalls = new ConcurrentQueue<string>();
        using var logs = new AssistantPrivacyLogs();
        using var transport = Provider(calls);
        using var owner = new KnowledgeChatProviderTransport((request, _) =>
        {
            ownerCalls.Enqueue(request.RequestUri!.AbsolutePath);
            Assert.Equal(HttpMethod.Get, request.Method);
            if (request.RequestUri.AbsolutePath.Contains("reservations"))
            {
                Assert.NotNull(request.Headers.Authorization);
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new
                {
                    success = true,
                    data = new { reservationId = PrivateId, state = "CONFIRMED", siteId = "22222222-2222-4222-8222-222222222222",
                        start = "2032-02-28T01:00:00Z", end = "2032-02-28T02:00:00Z", createdAt = "2032-02-27T00:00:00Z", vehicle = new { vehicleType = "CAR", displayLabel = "51A-123.45" } }
                }) });
            }
            if (request.RequestUri.AbsolutePath == "/api/vehicles")
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { success = true, data = new[] { new { id = PrivateId, vehicleType = "CAR", rawPlate = "51A-123.45" } } }) });
            Assert.Null(request.Headers.Authorization);
            // Failure/empty search turns must be excluded as well as cards.
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        });
        var configuration = new Dictionary<string, string?>
        {
            ["Assistant:Reads:Operations:Enabled"] = "true", ["Assistant:Reads:Operations:Origin"] = "https://synthetic-operations.invalid",
            ["Assistant:Reads:Search:Enabled"] = "true", ["Assistant:Reads:Search:Origin"] = "https://synthetic-search.invalid",
            ["Assistant:Reads:Search:MaxAgeSeconds"] = "60", ["Assistant:Reads:Search:ClockSkewSeconds"] = "2"
        };
        await using var host = await Start("driver", transport, pipeline, ownerRead: owner, configuration: configuration, logs: logs);
        var conversation = await host.OpenConversation();
        var first = await Data(await host.PostChat(conversation, read, 0, origin: new SearchOrigin(10.123456m, 105.654321m, "gps")));
        var answer = first.GetProperty("answer");
        Assert.Equal(read.StartsWith("find") ? "dependency_unavailable" : "answered", answer.GetProperty("outcome").GetString());
        Assert.Single(ownerCalls);
        Assert.Empty(calls);
        if (pipeline == "legacy")
        {
            await Data(await host.PostChat(conversation, Faq, first.GetProperty("revision").GetInt64()));
            Assert.Empty(calls);
            Assert.DoesNotContain(logs.Lines, line => line.Contains(PrivateId) || line.Contains("51A-123.45"));
            return;
        }
        await Data(await host.PostChat(conversation, Faq, first.GetProperty("revision").GetInt64()));
        var payload = Assert.Single(calls);
        Assert.Empty(payload.GetProperty("history").EnumerateArray());
        foreach (var forbidden in new[] { PrivateId, "51A-123.45", "10.123456", "105.654321", read })
        {
            Assert.DoesNotContain(forbidden, payload.GetRawText());
            Assert.DoesNotContain(logs.Lines, line => line.Contains(forbidden, StringComparison.Ordinal));
        }
        // Application history is still available and scoped, independently of provider history.
        var history = await Data(await host.Get($"{Conversations}/{conversation}/messages"));
        Assert.Equal(4, history.GetProperty("items").GetArrayLength());
    }

    [Theory]
    [InlineData("guest")]
    [InlineData("driver")]
    public async Task P07RejectedPrivateReplyNeverEntersRepairOrFallbackPayload(string role)
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var transport = Provider(calls, "Open Unknown Screen. " + PrivateId + " 51A-123.45 10.123456,105.654321");
        await using var host = await Start(role, transport);
        var answer = await Ask(host, role, Faq);
        Assert.Single(calls); // No repair of private provider output.
        Assert.DoesNotContain(PrivateId, answer.GetRawText());
        Assert.DoesNotContain("51A-123.45", answer.GetRawText());
        Assert.DoesNotContain("10.123456", answer.GetRawText());
    }

    private static async Task<JsonElement> Ask(KnowledgeChatPipelineHost host, string role, string question)
    {
        if (role == "guest") return await Data(await host.PostGuest(question));
        var page = await Data(await host.Get(Conversations));
        var items = page.GetProperty("items");
        var conversation = items.GetArrayLength() == 0 ? await host.OpenConversation() : items[0].GetProperty("id").GetGuid();
        var revision = items.GetArrayLength() == 0 ? 0 : items[0].GetProperty("revision").GetInt64();
        var result = await Data(await host.PostChat(conversation, question, revision));
        Assert.Equal("completed", result.GetProperty("state").GetString());
        return result.GetProperty("answer");
    }

    internal static KnowledgeChatProviderTransport Provider(ConcurrentQueue<JsonElement> calls, string reply = "Cars and motorcycles are supported.") => new(async (request, ct) =>
    {
        using var wire = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
        using var payload = JsonDocument.Parse(wire.RootElement.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString()!);
        calls.Enqueue(payload.RootElement.Clone());
        var text = JsonSerializer.Serialize(new { kind = "answer", reply, sourceIds = new[] { "vehicle-guide" } });
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { candidates = new[] { new { finishReason = "STOP", content = new { role = "model", parts = new[] { new { text } } } } } }) };
    });
}
