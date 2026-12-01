using System.Collections.Concurrent;
using System.Text.Json;
using SmartParking.IoTService.Application.Assistant.Knowledge;
using static SmartParking.IoTService.Tests.KnowledgeChatPipelineHost;

namespace SmartParking.IoTService.Tests;

public sealed class AssistantPrivacyAmountTests
{
    [Theory]
    [InlineData("phí 20.000đ có được hoàn không")]
    [InlineData("phí 10.000 đồng có được hoàn không")]
    [InlineData("gửi 1.000.000 VNĐ có được hoàn không")]
    [InlineData("đặt 20k, 30k thì sao")]
    [InlineData("hủy trước 15 phút hay 1,5 giờ thì sao")]
    [InlineData("cách 2.5 km và giảm 10% thì sao")]
    public void MoneyTimeAndDistanceAmountsAreNotCoordinates(string text) =>
        Assert.False(ProviderPrivacy.Unsafe(text));

    [Theory]
    [InlineData("10.7769, 106.7009")]
    [InlineData("tôi ở 10.7769 106.7009")]
    [InlineData("vị trí 10.7769")]
    [InlineData("10.7769 km, 106.7009 km")]
    [InlineData("10.7769 k, 106.7009 k")]
    public void RealCoordinatesRemainBlocked(string text) =>
        Assert.True(ProviderPrivacy.Unsafe(text));

    [Theory]
    [InlineData("guest")]
    [InlineData("driver")]
    public async Task MoneyAmountReachesTheProviderButCoordinatesDoNot(string role)
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var transport = AssistantPrivacyBoundaryTests.Provider(calls);
        await using var host = await Start(role, transport);

        await Ask(host, role, "phí 20.000đ có được hoàn không");
        Assert.NotEmpty(calls);
        Assert.Contains("20.000", calls.First().GetProperty("question").GetString());
        var sent = calls.Count;

        // Spaced unit: rejected as a coordinate before the fix.
        await Ask(host, role, "phí 10.000 đồng có được hoàn không");
        Assert.True(calls.Count > sent);
        Assert.Contains(calls, call => call.GetProperty("question").GetString()!.Contains("10.000 đồng", StringComparison.Ordinal));
        sent = calls.Count;

        var blocked = await Ask(host, role, "10.7769, 106.7009");
        Assert.Equal("clarification", blocked.GetProperty("outcome").GetString());
        Assert.DoesNotContain("10.7769", blocked.GetRawText());
        Assert.Equal(sent, calls.Count);
        Assert.DoesNotContain(calls, call => call.GetRawText().Contains("10.7769", StringComparison.Ordinal));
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
}
