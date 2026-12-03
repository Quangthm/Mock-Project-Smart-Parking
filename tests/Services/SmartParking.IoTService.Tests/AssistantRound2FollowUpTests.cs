using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using SmartParking.IoTService.Application.Assistant.Chat;
using static SmartParking.IoTService.Tests.KnowledgeChatPipelineHost;

namespace SmartParking.IoTService.Tests;

public sealed class AssistantRound2FollowUpTests
{
    [Theory]
    [InlineData("driver", "Nói rõ hơn")]
    [InlineData("owner", "Giải thích thêm")]
    [InlineData("admin", "Nói rõ hơn")]
    [InlineData("driver", "tell me more")]
    [InlineData("owner", "explain more")]
    [InlineData("admin", "còn gì nữa")]
    public async Task OnlyImmediatelyPreviousSafeFaqQuestionCrossesBoundary(string role, string followUp)
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var transport = Capture(calls);
        await using var host = await Start(role, transport);
        var conversation = await host.OpenConversation("vi");
        const string question = "Gói tháng là gì?";
        var first = await Data(await host.PostChat(conversation, question, 0));
        var second = await Data(await host.PostChat(conversation, followUp, first.GetProperty("revision").GetInt64()));
        Assert.Equal("answered", second.GetProperty("answer").GetProperty("outcome").GetString());
        Assert.Equal(2, calls.Count);
        var payload = calls.Last();
        Assert.Contains(question, payload.GetProperty("question").GetString());
        Assert.Empty(payload.GetProperty("history").EnumerateArray());
        Assert.DoesNotContain(first.GetProperty("answer").GetProperty("content").GetString()!, payload.GetRawText());
        Assert.DoesNotContain(conversation.ToString(), payload.GetRawText());
        Assert.DoesNotContain("vehicleId", payload.GetRawText());
    }

    [Theory]
    [InlineData("Tìm bãi ô tô gần tôi")]
    [InlineData("Xe của tôi")]
    [InlineData("Mật khẩu của tôi là Synthetic@83921")]
    [InlineData("chi tiết lịch đặt 11111111-1111-4111-8111-111111111113")]
    public async Task ReadSearchSensitiveAndSystemTurnsCannotSupplyFollowUpContext(string prior)
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var transport = Capture(calls);
        await using var host = await Start("driver", transport);
        var conversation = await host.OpenConversation("vi");
        var first = await Data(await host.PostChat(conversation, prior, 0, origin: new(10.123456m, 105.654321m, "gps")));
        Assert.Empty(calls);
        await Data(await host.PostChat(conversation, "Nói rõ hơn", first.GetProperty("revision").GetInt64()));
        var payload = Assert.Single(calls);
        Assert.Equal("Nói rõ hơn", payload.GetProperty("question").GetString());
        Assert.Empty(payload.GetProperty("history").EnumerateArray());
        foreach (var value in new[] { prior, "10.123456", "105.654321", "11111111-1111-4111-8111-111111111113", "Synthetic@83921" })
            Assert.DoesNotContain(value, payload.GetRawText());
    }

    [Fact]
    public async Task GuestFollowUpHasNoPreviousQuestion()
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var transport = Capture(calls);
        await using var host = await Start("guest", transport);
        await Data(await host.PostGuest("Gói tháng là gì?"));
        await Data(await host.PostGuest("Nói rõ hơn"));
        Assert.Equal("Nói rõ hơn", calls.Last().GetProperty("question").GetString());
        Assert.Empty(calls.Last().GetProperty("history").EnumerateArray());
    }

    [Fact]
    public async Task FailedTurnDoesNotExposeOlderFaqAsImmediateContext()
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var transport = Capture(calls);
        await using var host = await Start("driver", transport);
        var conversation = await host.OpenConversation("vi");
        var first = await Data(await host.PostChat(conversation, "Gói tháng là gì?", 0));
        var scope = new ChatScope(host.Account, "driver");
        var requestId = Guid.NewGuid();
        await host.ChatStore.Admit(scope, new(conversation, requestId, first.GetProperty("revision").GetInt64(), "Synthetic failed private turn"),
            "synthetic-fingerprint", new(1, host.Knowledge.Fingerprint, host.Knowledge.Version), 10000, default);
        var failed = await host.ChatStore.Finish(scope, conversation, requestId, null, "INTERNAL_ERROR", false, default);
        await Data(await host.PostChat(conversation, "Nói rõ hơn", failed.Revision));
        Assert.Equal(2, calls.Count);
        Assert.Equal("Nói rõ hơn", calls.Last().GetProperty("question").GetString());
        Assert.DoesNotContain("Synthetic failed private turn", calls.Last().GetRawText());
        Assert.DoesNotContain("Gói tháng là gì?", calls.Last().GetRawText());
    }

    [Theory]
    [InlineData("secret=synthetic-83921")]
    [InlineData("51A-123.45")]
    [InlineData("10.123456,105.654321")]
    [InlineData("11111111-1111-4111-8111-111111111113")]
    public async Task EvenFaqShapedUnsafeQuestionCannotBeBorrowedOrSkippedToOlderTurn(string privateValue)
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var transport = Capture(calls);
        await using var host = await Start("driver", transport);
        var conversation = await host.OpenConversation("vi");
        var source = new SmartParking.IoTService.Application.Assistant.Guest.GuestSource("monthly-yearly-guide", "0.4.1", "vi", "Synthetic", "Synthetic");
        var answer = new ChatMessage(Guid.NewGuid(), 0, "assistant", "Old answer must stay local", host.Now, Guid.NewGuid(), "answered", [source], [], "ai", []);
        host.ChatStore.ContextOverride = [new("Gói tháng là gì? " + privateValue, answer), new("Older safe FAQ must not be used", answer)];
        await Data(await host.PostChat(conversation, "Nói rõ hơn", 0));
        var payload = Assert.Single(calls);
        Assert.Equal("Nói rõ hơn", payload.GetProperty("question").GetString());
        foreach (var forbidden in new[] { privateValue, "Old answer must stay local", "Older safe FAQ must not be used" })
            Assert.DoesNotContain(forbidden, payload.GetRawText());
    }

    private static KnowledgeChatProviderTransport Capture(ConcurrentQueue<JsonElement> calls) => new(async (request, ct) =>
    {
        using var wire = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
        using var input = JsonDocument.Parse(wire.RootElement.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString()!);
        calls.Enqueue(input.RootElement.Clone());
        var reply = input.RootElement.GetProperty("answerLanguage").GetString() == "en"
            ? "A monthly pass does not reserve capacity while the vehicle is outside. Consult the applicable published terms."
            : "Gói tháng không giữ sức chứa khi xe ở ngoài; đây là hướng dẫn chung theo chính sách áp dụng.";
        var text = JsonSerializer.Serialize(new { kind = "answer", reply, sourceIds = new[] { "monthly-yearly-guide" } });
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { candidates = new[] { new { finishReason = "STOP", content = new { role = "model", parts = new[] { new { text } } } } } }) };
    });
}
