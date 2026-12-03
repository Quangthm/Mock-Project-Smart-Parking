using System.Collections.Concurrent;
using System.Text.Json;
using static SmartParking.IoTService.Tests.KnowledgeChatPipelineHost;

namespace SmartParking.IoTService.Tests;

public sealed class AssistantRound2RefundTests
{
    [Theory]
    [InlineData("Hủy trước 10 phút?", "10", "0%")]
    [InlineData("Hủy trước 14 phút?", "14", "0%")]
    [InlineData("Đúng 15 phút trước giờ bắt đầu tôi hủy thì sao?", "15", "50%")]
    [InlineData("Hủy trước 20 phút?", "20", "50%")]
    [InlineData("Hủy trước 29 phút?", "29", "50%")]
    [InlineData("Hủy trước 30 phút?", "30", "100%")]
    [InlineData("Hủy trước 45 phút?", "45", "100%")]
    [InlineData("Hủy trước nửa tiếng?", "30", "100%")]
    [InlineData("Hủy trước 1 tiếng?", "60", "100%")]
    [InlineData("If I cancel 10 minutes before the start?", "10", "0%")]
    [InlineData("If I cancel 15 minutes before the start?", "15", "50%")]
    [InlineData("If I cancel 30 minutes before the start?", "30", "100%")]
    [InlineData("Nếu tôi hủy trước 30 phút để không bị no-show thì được hoàn bao nhiêu?", "30", "100%")]
    public async Task SingleTierIsPublishedDeterministicAndPreservesExactLeadTime(string question, string duration, string rate)
    {
        foreach (var role in new[] { "guest", "driver" })
        {
            var calls = new ConcurrentQueue<JsonElement>();
            using var provider = AssistantPrivacyBoundaryTests.Provider(calls);
            await using var host = await Start(role, provider);
            var answer = role == "guest" ? await Data(await host.PostGuest(question))
                : (await Data(await host.PostChat(await host.OpenConversation(), question, 0))).GetProperty("answer");
            var content = answer.GetProperty("content").GetString()!;
            Assert.Equal("knowledge", answer.GetProperty("mode").GetString());
            Assert.Contains(duration + (question.StartsWith("If") ? " minutes" : " phút"), content);
            Assert.Contains(rate, content);
            Assert.Contains(question.StartsWith("If") ? "default" : "mặc định", content);
            Assert.Contains(question.StartsWith("If") ? "verification" : "xác minh", content);
            Assert.Equal("cancellation-refund-guide", answer.GetProperty("sources")[0].GetProperty("articleId").GetString());
            Assert.Empty(calls);
        }
    }

    [Theory]
    [InlineData("Không đến thì có được hoàn không?", "NO_SHOW")]
    [InlineData("What is refunded for a no-show?", "NO_SHOW")]
    public async Task NoShowIsDistinctFromUnpaidExpiry(string question, string marker)
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var provider = AssistantPrivacyBoundaryTests.Provider(calls);
        await using var host = await Start("guest", provider);
        var answer = await Data(await host.PostGuest(question));
        var content = answer.GetProperty("content").GetString()!;
        Assert.Contains("0%", content); Assert.Contains(marker, content);
        Assert.Contains(question.StartsWith("What") ? "unpaid" : "chưa thanh toán", content);
        Assert.Empty(calls);
    }

    [Theory]
    [InlineData("Hủy trước 10 phút hoặc 30 phút thì hoàn bao nhiêu?")]
    [InlineData("Hủy gói tháng trước 30 phút thì sao?")]
    [InlineData("Bãi hủy trước 20 phút thì sao?")]
    [InlineData("Nếu tôi hủy trước 30 phút hoặc no-show thì hoàn thế nào?")]
    [InlineData("Tôi không hủy trước 30 phút mà không đến thì được hoàn bao nhiêu?")]
    [InlineData("Tôi không muốn hủy trước 30 phút, tôi muốn đổi giờ thì sao?")]
    [InlineData("I do not want to cancel 30 minutes before the start; can I change the time?")]
    public async Task MultipleTimesPassAndFacilityCancellationKeepLlm(string question)
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var provider = AssistantPrivacyBoundaryTests.Provider(calls);
        await using var host = await Start("guest", provider);
        await Data(await host.PostGuest(question)); Assert.NotEmpty(calls);
    }
}
