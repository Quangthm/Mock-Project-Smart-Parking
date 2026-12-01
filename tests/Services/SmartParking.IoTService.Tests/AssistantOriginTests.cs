using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using SmartParking.IoTService.Application.Assistant.Chat;
using static SmartParking.IoTService.Tests.KnowledgeChatPipelineHost;

namespace SmartParking.IoTService.Tests;

public sealed class AssistantOriginTests
{
    [Fact]
    public async Task OriginOmissionKeepsTheFingerprintOfPreviouslyAdmittedRequests()
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var transport = AssistantPrivacyBoundaryTests.Provider(calls);
        await using var host = await Start("driver", transport);
        var id = await host.OpenConversation();
        var key = Guid.NewGuid();
        const string message = "Which vehicle types does SmartPark support?";
        await Data(await host.PostChat(id, message, 0, key));
        var expected = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { Message = message, ExpectedRevision = (long?)0 }))));
        Assert.Equal(expected, host.ChatStore.Entries[id].Requests[key].Fingerprint);
        await Data(await host.PostChat(id, message, 0, key));
        using var changed = await host.PostChat(id, message, 0, key, new(10, 105, "gps"));
        Assert.Equal(HttpStatusCode.Conflict, changed.StatusCode);
        Assert.Single(calls);
    }

    [Theory]
    [InlineData("gps", -90, -180)]
    [InlineData("manual", 90, 180)]
    [InlineData("history", 10, 105)]
    public async Task OptionalOriginIsAcceptedButNotStoredOrSentToFaq(string source, decimal lat, decimal lon)
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var transport = AssistantPrivacyBoundaryTests.Provider(calls);
        using var logs = new AssistantPrivacyLogs();
        await using var host = await Start("driver", transport, logs: logs);
        var id = await host.OpenConversation();
        var key = Guid.NewGuid();
        const string question = "Which vehicle types does SmartPark support?";
        var origin = new SearchOrigin(lat, lon, source);
        var result = await Data(await host.PostChat(id, question, 0, key, origin));
        Assert.Equal("completed", result.GetProperty("state").GetString());
        Assert.DoesNotContain("latitude", Assert.Single(calls).GetRawText());
        var history = await Data(await host.Get($"{Conversations}/{id}/messages"));
        Assert.Equal(question, history.GetProperty("items")[0].GetProperty("content").GetString());
        Assert.DoesNotContain("origin", history.GetRawText());
        Assert.DoesNotContain(logs.Lines, line => line.Contains("latitude") || line.Contains(question));
        var replay = await Data(await host.PostChat(id, question, 0, key, origin));
        Assert.Equal(result.GetRawText(), replay.GetRawText());
        using var conflict = await host.PostChat(id, question, 0, key, origin with { Source = source == "gps" ? "manual" : "gps" });
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Contains("IDEMPOTENCY_CONFLICT", await conflict.Content.ReadAsStringAsync());
        Assert.Single(calls);
    }

    [Theory]
    [InlineData("{\"latitude\":91,\"longitude\":0,\"source\":\"gps\"}")]
    [InlineData("{\"latitude\":0,\"longitude\":-181,\"source\":\"manual\"}")]
    [InlineData("{\"latitude\":0,\"longitude\":0,\"source\":\"spoof\"}")]
    [InlineData("{\"latitude\":0,\"longitude\":0}")]
    [InlineData("{\"source\":\"gps\"}")]
    [InlineData("{\"latitude\":null,\"longitude\":0,\"source\":\"gps\"}")]
    [InlineData("{\"latitude\":\"NaN\",\"longitude\":0,\"source\":\"gps\"}")]
    [InlineData("{\"latitude\":1e999,\"longitude\":0,\"source\":\"gps\"}")]
    public async Task InvalidOriginFailsOnBothSurfacesBeforeDispatch(string origin)
    {
        foreach (var role in new[] { "guest", "driver" })
        {
            var calls = new ConcurrentQueue<JsonElement>();
            using var transport = AssistantPrivacyBoundaryTests.Provider(calls);
            await using var host = await Start(role, transport);
            var route = role == "guest" ? "/api/assistant/guest/messages" : $"{Conversations}/{await host.OpenConversation()}/messages";
            var body = "{\"requestId\":\"" + Guid.NewGuid() + "\",\"clientMessageId\":\"" + Guid.NewGuid() +
                "\",\"expectedRevision\":0,\"message\":\"Which vehicles are supported?\",\"locale\":\"en\",\"origin\":" + origin + "}";
            using var response = await host.Send(new HttpRequestMessage(HttpMethod.Post, route) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Empty(calls);
        }
    }

    [Fact]
    public async Task GuestOriginIsAcceptedAndOldClientStillWorks()
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var transport = AssistantPrivacyBoundaryTests.Provider(calls);
        await using var host = await Start("guest", transport);
        const string question = "Which vehicle types does SmartPark support?";
        await Data(await host.PostGuest(question));
        using var message = new HttpRequestMessage(HttpMethod.Post, "/api/assistant/guest/messages")
        { Content = JsonContent.Create(new { requestId = Guid.NewGuid(), message = question, locale = "en", origin = new { latitude = 10.123456, longitude = 105.654321, source = "history" } }) };
        await Data(await host.Send(message));
        Assert.Equal(2, calls.Count);
        Assert.All(calls, payload => { Assert.DoesNotContain("10.123456", payload.GetRawText()); Assert.DoesNotContain("105.654321", payload.GetRawText()); });
    }
}
