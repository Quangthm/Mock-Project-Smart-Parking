using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using static SmartParking.IoTService.Tests.KnowledgeChatPipelineHost;

namespace SmartParking.IoTService.Tests;

public sealed class AssistantKnowledgeContainmentTests
{
    [Theory]
    [InlineData("guest", "llm", "en")]
    [InlineData("driver", "llm", "en")]
    [InlineData("guest", "legacy", "en")]
    [InlineData("driver", "legacy", "en")]
    [InlineData("guest", "llm", "vi")]
    [InlineData("driver", "llm", "vi")]
    [InlineData("guest", "legacy", "vi")]
    [InlineData("driver", "legacy", "vi")]
    public async Task CD14BookingModesHoldDepositAndPreparationAreContained(string role, string pipeline, string locale)
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var transport = AssistantPrivacyBoundaryTests.Provider(calls);
        await using var host = await Start(role, transport, pipeline);
        var questions = locale == "en"
            ? new[] { "How do I book parking?", "What booking modes are supported?", "How does the payment hold work?", "How is the deposit determined?" }
            : new[] { "Cách đặt chỗ?", "Có các chế độ đặt nào?", "Giữ chỗ trong bao lâu?", "Tiền cọc được quyết định thế nào?" };
        var conversation = role == "driver" ? await host.OpenConversation(locale) : Guid.Empty;
        long revision = 0;
        foreach (var question in questions)
        {
            JsonElement answer;
            if (role == "guest") answer = await Data(await host.PostGuestWith(question, null, new { locale }));
            else
            {
                var result = await Data(await host.PostChat(conversation, question, revision));
                revision = result.GetProperty("revision").GetInt64();
                answer = result.GetProperty("answer");
            }
            AssistantContainmentAssertions.Check(answer, locale);
        }
        Assert.Empty(calls);
    }

    [Fact]
    public async Task CD14EntireProviderCollectionExcludesOutdatedBookingEvenForUnrelatedFaq()
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var transport = AssistantPrivacyBoundaryTests.Provider(calls);
        await using var host = await Start("guest", transport);
        await Data(await host.PostGuest("Which vehicle types does SmartPark support?"));
        var payload = Assert.Single(calls);
        Assert.DoesNotContain(payload.GetProperty("sources").EnumerateArray(), item => item.GetProperty("id").GetString() == "booking-guide");
        foreach (var phrase in new[] { "preferred-slot, zone or compatible-capacity", "Capacity booking reserves", "positive price requires", "price is genuinely zero", "theo sức chứa", "Ô ưu tiên chỉ là ô mong muốn" })
            Assert.DoesNotContain(phrase, payload.GetRawText(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ContainmentCanBeConfiguredWithoutChangingPublication()
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var transport = AssistantPrivacyBoundaryTests.Provider(calls);
        await using var host = await Start("guest", transport, configuration: new Dictionary<string, string?> { ["Assistant:Faq:ContainOutdatedBooking"] = "false" });
        await Data(await host.PostGuest("Which vehicle types does SmartPark support?"));
        Assert.Contains(Assert.Single(calls).GetProperty("sources").EnumerateArray(), item => item.GetProperty("id").GetString() == "booking-guide");
    }

    [Fact]
    public async Task P08ProviderFailureRetriesOnlyCleanCurrentFaqAndExpiredTokenCannotReadHistory()
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var transport = new KnowledgeChatProviderTransport(async (request, ct) =>
        {
            using var wire = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            using var payload = JsonDocument.Parse(wire.RootElement.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString()!);
            calls.Enqueue(payload.RootElement.Clone());
            return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        });
        using var logs = new AssistantPrivacyLogs();
        await using var host = await Start("driver", transport, logs: logs);
        var id = await host.OpenConversation();
        var answer = await Data(await host.PostChat(id, "Which vehicle types does SmartPark support?", 0,
            origin: new(10.123456m, 105.654321m, "manual")));
        Assert.Equal("system", answer.GetProperty("answer").GetProperty("mode").GetString());
        Assert.Equal(2, calls.Count);
        Assert.All(calls, payload => { Assert.Empty(payload.GetProperty("history").EnumerateArray()); Assert.DoesNotContain("10.123456", payload.GetRawText()); });
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{Conversations}/{id}/messages");
        request.Headers.Authorization = new("Bearer", host.Token("driver", host.Now.AddMinutes(-10)));
        using var denied = await host.Send(request);
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        Assert.DoesNotContain(logs.Lines, line => line.Contains("10.123456") || line.Contains("105.654321"));
    }
}
