using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using SmartParking.IoTService.Application.Assistant.Chat;
using static SmartParking.IoTService.Tests.KnowledgeChatPipelineHost;

namespace SmartParking.IoTService.Tests;

public sealed class AssistantSearchFailuresTests
{
    [Fact]
    public async Task StructuredSearchCardsAndQueryNeverBecomeProviderHistory()
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var provider = AssistantPrivacyBoundaryTests.Provider(calls);
        const string site = "22222222-2222-4222-8222-222222222222";
        using var logs = new AssistantPrivacyLogs();
        using var owner = new KnowledgeChatProviderTransport((request, _) =>
        {
            Assert.Equal(HttpMethod.Get, request.Method); Assert.Null(request.Headers.Authorization);
            var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(request.RequestUri!.Query);
            Assert.Equal("10.123456", query["lat"]); Assert.Equal("105.654321", query["lon"]);
            Assert.Equal("Synthetic", query["keyword"]); Assert.Equal("price", query["sort"]); Assert.Equal("19", query["limit"]);
            var now = DateTimeOffset.UtcNow;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new
            {
                success = true, data = new ParkingSearchPage([new(Guid.Parse(site), "Synthetic", "Synthetic", 10, 105, 12, "outdoor", ["CAR"],
                    new("current", 3, now, null), new("tariff", 10000, "hour", 1, now), new(now, now, now),
                    new(new("fresh", null), new("fresh", null), new("fresh", null)))], "opaque-synthetic-cursor", now)
            }) });
        });
        await using var host = await Start("driver", provider, ownerRead: owner, configuration: new Dictionary<string, string?>
        {
            ["Assistant:Reads:Search:Enabled"] = "true", ["Assistant:Reads:Search:Origin"] = "https://synthetic-search.invalid",
            ["Assistant:Reads:Search:MaxAgeSeconds"] = "60", ["Assistant:Reads:Search:ClockSkewSeconds"] = "5"
        }, logs: logs);
        var id = await host.OpenConversation("en");
        var result = await Data(await host.PostChat(id, "find parking car site named Synthetic cheapest", 0,
            origin: new SearchOrigin(10.123456m, 105.654321m, "gps")));
        var answer = result.GetProperty("answer");
        Assert.Equal("completed", result.GetProperty("state").GetString());
        Assert.Equal("answered", answer.GetProperty("outcome").GetString());
        Assert.Equal(Guid.Parse(site), Assert.Single(answer.GetProperty("cards").EnumerateArray()).GetProperty("parking").GetProperty("siteId").GetGuid());
        Assert.Empty(calls);
        await Data(await host.PostChat(id, "Which vehicle types does SmartPark support?", result.GetProperty("revision").GetInt64()));
        var payload = Assert.Single(calls);
        Assert.Empty(payload.GetProperty("history").EnumerateArray());
        foreach (var value in new[] { site, "10.123456", "105.654321", "opaque-synthetic-cursor" })
        {
            Assert.DoesNotContain(value, payload.GetRawText());
            Assert.DoesNotContain(logs.Lines, line => line.Contains(value));
        }
    }

    [Fact]
    public async Task S14ValidEmptyIsDistinctAndNeverCallsProvider()
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var provider = AssistantPrivacyBoundaryTests.Provider(calls);
        using var owner = new KnowledgeChatProviderTransport((request, _) =>
        {
            Assert.Equal(HttpMethod.Get, request.Method); Assert.Null(request.Headers.Authorization);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new
                { success = true, data = new ParkingSearchPage([], null, DateTimeOffset.UtcNow) }) });
        });
        await using var host = await Start("driver", provider, ownerRead: owner, configuration: new Dictionary<string, string?>
        {
            ["Assistant:Reads:Search:Enabled"] = "true", ["Assistant:Reads:Search:Origin"] = "https://synthetic-search.invalid",
            ["Assistant:Reads:Search:MaxAgeSeconds"] = "60", ["Assistant:Reads:Search:ClockSkewSeconds"] = "5"
        });
        var id = await host.OpenConversation("vi");
        var answer = (await Data(await host.PostChat(id, "tìm bãi tên Synthetic cho ô tô", 0,
            origin: new SearchOrigin(10, 105, "manual")))).GetProperty("answer");
        Assert.Equal("empty", answer.GetProperty("outcome").GetString());
        Assert.Contains("khu vực và bộ lọc", answer.GetProperty("content").GetString());
        Assert.Empty(answer.GetProperty("cards").EnumerateArray()); Assert.Empty(calls);
    }

    [Theory]
    [InlineData(400, "VALIDATION_FAILED", "validation_failed", "bộ lọc", "filters")]
    [InlineData(400, "INVALID_CURSOR", "invalid_cursor", "Mã trang", "cursor is invalid")]
    [InlineData(409, "SEARCH_CHANGED", "search_changed", "đã thay đổi", "have changed")]
    [InlineData(409, "CURSOR_EXPIRED", "cursor_expired", "hết hạn", "has expired")]
    [InlineData(429, "RATE_LIMITED", "rate_limit", "quá nhiều", "Too many")]
    [InlineData(503, "DEPENDENCY_UNAVAILABLE", "dependency_unavailable", "gián đoạn", "dependencies")]
    [InlineData(504, "DEPENDENCY_TIMEOUT", "timeout", "quá thời gian", "timed out")]
    [InlineData(400, "PRIVATE_UNKNOWN", "dependency_unavailable", "gián đoạn", "dependencies")]
    public async Task S14S21OwnerErrorsHaveDistinctSafeBilingualMessages(int status, string code, string outcome, string vi, string en)
    {
        foreach (var english in new[] { false, true })
        {
            var calls = new ConcurrentQueue<JsonElement>();
            using var provider = AssistantPrivacyBoundaryTests.Provider(calls);
            var ownerCalls = 0;
            using var owner = new KnowledgeChatProviderTransport((request, _) =>
            {
                ownerCalls++; Assert.Equal(HttpMethod.Get, request.Method); Assert.Null(request.Headers.Authorization);
                return Task.FromResult(new HttpResponseMessage((HttpStatusCode)status) { Content = JsonContent.Create(new
                    { success = false, code, message = "PRIVATE_OWNER_MESSAGE", errors = new[] { "PRIVATE_DETAIL" }, traceId = "synthetic" }) });
            });
            using var logs = new AssistantPrivacyLogs();
            await using var host = await Start("driver", provider, ownerRead: owner, configuration: new Dictionary<string, string?>
            {
                ["Assistant:Reads:Search:Enabled"] = "true", ["Assistant:Reads:Search:Origin"] = "https://synthetic-search.invalid",
                ["Assistant:Reads:Search:MaxAgeSeconds"] = "60", ["Assistant:Reads:Search:ClockSkewSeconds"] = "5"
            }, logs: logs);
            var id = await host.OpenConversation(english ? "en" : "vi");
            var answer = (await Data(await host.PostChat(id, english ? "find parking car cheapest" : "tìm bãi ô tô rẻ nhất", 0,
                origin: new SearchOrigin(10.123456m, 105.654321m, "gps")))).GetProperty("answer");
            Assert.Equal(outcome, answer.GetProperty("outcome").GetString());
            Assert.Contains(english ? en : vi, answer.GetProperty("content").GetString());
            Assert.Empty(answer.GetProperty("cards").EnumerateArray()); Assert.Empty(calls); Assert.Equal(1, ownerCalls);
            Assert.DoesNotContain("PRIVATE", answer.GetRawText());
            Assert.DoesNotContain(logs.Lines, line => line.Contains("10.123456") || line.Contains("105.654321") || line.Contains("PRIVATE_"));
        }
    }
}
