using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using SmartParking.IoTService.Application.Assistant.Chat;
using static SmartParking.IoTService.Tests.KnowledgeChatPipelineHost;

namespace SmartParking.IoTService.Tests;

public sealed class AssistantParkingContractApiTests
{
    [Theory]
    [InlineData("current", "exact", 3, 3)]
    [InlineData("current", "lowerBound", null, 3)]
    [InlineData("current", "lowerBound", null, 0)]
    [InlineData("current", "unknown", null, null)]
    [InlineData("current", null, 3, null)]
    [InlineData("interval", "exact", 3, 3)]
    [InlineData("interval", "lowerBound", null, 3)]
    [InlineData("interval", "lowerBound", null, 0)]
    [InlineData("interval", "unknown", null, null)]
    [InlineData("interval", null, 3, null)]
    public async Task GuestAndDriverApisPreserveAvailabilityQualityAndPriceUnits(
        string mode, string? quality, int? exact, int? minimum)
    {
        foreach (var role in new[] { "guest", "driver" })
        {
            var observedAt = DateTimeOffset.UtcNow;
            var ownerCalls = 0;
            using var provider = new KnowledgeChatProviderTransport((_, _) =>
                throw new InvalidOperationException("Structured parking data must not reach a model."));
            using var owner = new KnowledgeChatProviderTransport((request, _) =>
            {
                ownerCalls++;
                Assert.Equal(HttpMethod.Get, request.Method);
                Assert.Equal("/api/parking-search", request.RequestUri!.AbsolutePath);
                Assert.Null(request.Headers.Authorization);
                var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(request.RequestUri.Query);
                Assert.Equal(mode == "interval", query.ContainsKey("startAt"));
                Assert.Equal(mode == "interval", query.ContainsKey("endAt"));
                var known = exact.HasValue || minimum.HasValue;
                var row = new ParkingSummary(Guid.Parse("22222222-2222-4222-8222-222222222222"),
                    "Synthetic", "Synthetic address", 10, 105, 12, "outdoor", ["CAR"],
                    new(mode, exact, observedAt, known ? null : "unknown", minimum, quality),
                    new(mode == "interval" ? "estimate" : "tariff", mode == "interval" ? 20000 : 10000,
                        mode == "interval" ? "total" : "hour", 1, observedAt),
                    new(observedAt, observedAt, observedAt),
                    new(new("fresh", null), new(known ? "fresh" : "unknown", known ? null : "unknown"), new("fresh", null)));
                var envelope = JsonSerializer.SerializeToNode(new { success = true, data = new ParkingSearchPage([row], null, observedAt) },
                    new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
                if (quality is null)
                {
                    var legacy = envelope["data"]!["items"]![0]!["availability"]!.AsObject();
                    legacy.Remove("minimumAvailableCount");
                    legacy.Remove("countQuality");
                }
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(envelope)
                });
            });
            await using var host = await Start(role, provider, ownerRead: owner, configuration: new Dictionary<string, string?>
            {
                ["Assistant:Reads:Search:Enabled"] = "true",
                ["Assistant:Reads:Search:Origin"] = "https://synthetic-search.invalid",
                ["Assistant:Reads:Search:MaxAgeSeconds"] = "60",
                ["Assistant:Reads:Search:ClockSkewSeconds"] = "5"
            });
            observedAt = host.Now;
            var message = mode == "interval" ? "find parking car tomorrow from 2pm to 4pm" : "find parking car";
            var origin = new SearchOrigin(10, 105, "manual");
            var answer = role == "guest"
                ? await Data(await host.PostGuestWith(message, null, new { origin }))
                : (await Data(await host.PostChat(await host.OpenConversation("en"), message, 0, origin: origin))).GetProperty("answer");
            Assert.Equal("answered", answer.GetProperty("outcome").GetString());
            var parking = Assert.Single(answer.GetProperty("cards").EnumerateArray()).GetProperty("parking");
            var availability = parking.GetProperty("availability");
            Assert.Equal(exact, availability.GetProperty("availableCount").Deserialize<int?>());
            Assert.Equal(minimum, availability.GetProperty("minimumAvailableCount").Deserialize<int?>());
            Assert.Equal(quality, availability.GetProperty("countQuality").GetString());
            Assert.Equal(mode == "interval" ? "total" : "hour", parking.GetProperty("price").GetProperty("billingUnit").GetString());
            Assert.Equal(1, ownerCalls);
        }
    }
}
