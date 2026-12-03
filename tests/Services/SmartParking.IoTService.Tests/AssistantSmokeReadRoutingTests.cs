using System.Collections.Concurrent;
using System.Text.Json;
using static SmartParking.IoTService.Tests.KnowledgeChatPipelineHost;

namespace SmartParking.IoTService.Tests;

public sealed class AssistantSmokeReadRoutingTests
{
    [Theory]
    [InlineData("guest", "llm")]
    [InlineData("owner", "llm")]
    [InlineData("admin", "llm")]
    [InlineData("guest", "legacy")]
    [InlineData("owner", "legacy")]
    [InlineData("admin", "legacy")]
    public async Task PersonalReadsAndSearchUseHandoffWithoutProvider(string role, string pipeline)
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var transport = AssistantPrivacyBoundaryTests.Provider(calls);
        using var logs = new AssistantPrivacyLogs();
        await using var host = await Start(role, transport, pipeline, logs: logs);
        var id = role == "guest" ? Guid.Empty : await host.OpenConversation("vi");
        long revision = 0;
        foreach (var question in new[] { "Lịch đặt của tôi", "Tìm bãi ô tô gần tôi", "my bookings", "my vehicles" })
        {
            var answer = role == "guest"
                ? await Data(await host.PostGuestWith(question, null))
                : await Data(await host.PostChat(id, question, revision));
            if (role != "guest") { revision = answer.GetProperty("revision").GetInt64(); answer = answer.GetProperty("answer"); }
            var search = question.Contains("Tìm");
            Assert.Equal(search ? "clarification" : "handoff", answer.GetProperty("outcome").GetString());
            var content = answer.GetProperty("content").GetString()!;
            Assert.Contains(search ? "Search Parking" : question == "my vehicles" && role != "guest" ? "workspace" : "Driver", content);
            Assert.DoesNotContain("mã bí mật", content);
            Assert.Empty(answer.GetProperty("cards").EnumerateArray());
            if (role == "guest" && !search) Assert.Contains(answer.GetProperty("actions").EnumerateArray(), a => a.GetProperty("type").GetString() == "login");
        }
        Assert.Empty(calls);
        Assert.All(logs.Lines.Where(line => line.Contains("Assistant FAQ request.")), line => Assert.Contains("ProviderCalls: 0", line));
    }

    [Theory]
    [InlineData("guest", "llm")]
    [InlineData("owner", "llm")]
    [InlineData("admin", "llm")]
    [InlineData("guest", "legacy")]
    [InlineData("owner", "legacy")]
    [InlineData("admin", "legacy")]
    public async Task PrivateValuesStillReturnSensitiveReplyWithoutProvider(string role, string pipeline)
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var transport = AssistantPrivacyBoundaryTests.Provider(calls);
        await using var host = await Start(role, transport, pipeline);
        var id = role == "guest" ? Guid.Empty : await host.OpenConversation("vi");
        long revision = 0;
        foreach (var question in new[] { "Mã OTP của tôi là 482913", "reservation details 11111111-1111-4111-8111-111111111113", "Tìm bãi ô tô gần 10.123456,105.654321" })
        {
            var answer = role == "guest"
                ? await Data(await host.PostGuestWith(question, null, new { locale = "vi" }))
                : await Data(await host.PostChat(id, question, revision));
            if (role != "guest") { revision = answer.GetProperty("revision").GetInt64(); answer = answer.GetProperty("answer"); }
            Assert.Equal("clarification", answer.GetProperty("outcome").GetString());
            var content = answer.GetProperty("content").GetString()!;
            Assert.True(content.Contains("personal details or secrets") || content.Contains("thông tin cá nhân hoặc mã bí mật"), content);
        }
        Assert.Empty(calls);
    }

    [Theory]
    [InlineData("Lịch đặt của tôi", "gemini")]
    [InlineData("Tìm bãi ô tô gần tôi", "gemini")]
    [InlineData("my vehicles", "openai")]
    public async Task DirectProviderAdapterStillRejectsReadRequests(string question, string provider)
    {
        using var transport = new KnowledgeChatProviderTransport((_, _) => throw new InvalidOperationException("Read request reached provider."));
        var request = new SmartParking.IoTService.Application.Assistant.Knowledge.KnowledgeChatRequest(
            question, "en", "guest", "Synthetic instructions", "Synthetic navigation", [], []);
        var adapter = new SmartParking.IoTService.Infrastructure.Assistant.Guest.GuestAnswerFactory(transport)
            .CreateKnowledgeChat(request, new("synthetic", "synthetic", []), _ => throw new InvalidOperationException("Unexpected fallback."));
        await Assert.ThrowsAsync<SmartParking.IoTService.Application.Assistant.Knowledge.DemoGroundedUnavailableException>(() =>
            adapter.GenerateAsync(provider, "synthetic-model", "synthetic-key", question, default));
        Assert.Null(transport.ClientName);
    }
}
