using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using SmartParking.IoTService.Application.Assistant.Chat;
using static SmartParking.IoTService.Tests.KnowledgeChatPipelineHost;

namespace SmartParking.IoTService.Tests;

public sealed class AssistantPlaceSearchTests
{
    [Theory]
    [InlineData("guest", "tìm bãi tên Huy cho ô tô", "Huy")]
    [InlineData("driver", "tìm bãi tên Huy cho ô tô", "Huy")]
    [InlineData("guest", "find parking named Cancel Hall for car", "Cancel Hall")]
    [InlineData("driver", "find parking named Cancel Hall for car", "Cancel Hall")]
    [InlineData("guest", "tìm bãi tên Synthetic Car Palace cho ô tô", "Synthetic Car Palace")]
    [InlineData("driver", "tìm bãi tên Synthetic Car Palace cho ô tô", "Synthetic Car Palace")]
    [InlineData("guest", "tìm bãi tên Synthetic Mai Lotus cho ô tô", "Synthetic Mai Lotus")]
    [InlineData("driver", "tìm bãi tên Synthetic Mai Lotus cho ô tô", "Synthetic Mai Lotus")]
    public async Task VehicleChoiceNamedSiteRoundtripKeepsOwnerSearchAndNeverCallsProvider(string role, string question, string keyword)
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var provider = AssistantPrivacyBoundaryTests.Provider(calls);
        var reads = 0;
        using var owner = new KnowledgeChatProviderTransport((request, _) =>
        {
            reads++;
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal("/api/parking-search", request.RequestUri!.AbsolutePath);
            var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(request.RequestUri.Query);
            Assert.Equal(keyword, query["keyword"].ToString()); Assert.Equal("CAR", query["vehicleType"].ToString());
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new
                { success = true, data = new ParkingSearchPage([], null, DateTimeOffset.UtcNow) }) });
        });
        await using var host = await Start(role, provider, ownerRead: owner, configuration: new Dictionary<string, string?>
        {
            ["Assistant:Reads:Search:Enabled"] = "true", ["Assistant:Reads:Search:Origin"] = "https://synthetic-search.invalid",
            ["Assistant:Reads:Search:MaxAgeSeconds"] = "60", ["Assistant:Reads:Search:ClockSkewSeconds"] = "5"
        });
        var origin = new SearchOrigin(11.234567m, 106.765432m, "manual");
        var result = role == "guest" ? await Data(await host.PostGuestWith(question, null, new { origin }))
            : (await Data(await host.PostChat(await host.OpenConversation(), question, 0, origin: origin))).GetProperty("answer");
        Assert.Equal("empty", result.GetProperty("outcome").GetString());
        Assert.Equal(1, reads); Assert.Empty(calls);
    }

    [Theory]
    [InlineData("Synthetic Car Palace")]
    [InlineData("Synthetic Mai Lotus")]
    public void LiteralSiteWordsDoNotSupplyVehicleOrDate(string name)
    {
        var parsed = ParkingSearchParser.Parse("tìm bãi tên " + name, new(11.234567m, 106.765432m, "manual"), DateTimeOffset.UtcNow);
        Assert.Contains("vehicle", parsed.Problems);
        Assert.Null(parsed.Query);
    }

    [Theory]
    [InlineData("tìm bãi tên Minh Huy ô tô mai từ 8h đến 10h", "Minh Huy")]
    [InlineData("find car parking named Synthetic tomorrow from 8am to 10am", "Synthetic")]
    public void NamedSiteRetainsExistingVehicleAndTomorrowIntervalSuffix(string question, string keyword)
    {
        var parsed = ParkingSearchParser.Parse(question, new(11.234567m, 106.765432m, "manual"), DateTimeOffset.Parse("2032-02-28T00:00:00Z"));
        var query = Assert.IsType<ParkingSearch>(parsed.Query);
        Assert.Equal(keyword, query.Keyword); Assert.Equal("CAR", query.VehicleType);
        Assert.NotNull(query.StartAt); Assert.NotNull(query.EndAt);
    }

    [Theory]
    [InlineData("guest", "llm")]
    [InlineData("driver", "llm")]
    [InlineData("guest", "legacy")]
    [InlineData("driver", "legacy")]
    public async Task MissingVehicleOffersReadOnlyChoicesWithoutProviderOrOwnerCall(string role, string pipeline)
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var provider = AssistantPrivacyBoundaryTests.Provider(calls);
        using var owner = new KnowledgeChatProviderTransport((_, _) => throw new InvalidOperationException("A vehicle type must be chosen first."));
        await using var host = await Start(role, provider, pipeline, ownerRead: owner);
        const string text = "tìm bãi gần tôi radius=2";
        var result = role == "guest" ? await Data(await host.PostGuest(text))
            : (await Data(await host.PostChat(await host.OpenConversation(), text, 0))).GetProperty("answer");
        Assert.Equal("clarification", result.GetProperty("outcome").GetString());
        var action = Assert.Single(result.GetProperty("actions").EnumerateArray());
        Assert.Equal("parking_vehicle_query", action.GetProperty("type").GetString());
        Assert.Equal(text, action.GetProperty("searchMessage").GetString());
        Assert.Empty(calls);
    }

    [Theory]
    [InlineData("guest", "Answer in English: find car parking monthly near Synthetic Center")]
    [InlineData("driver", "Answer in English: find car parking monthly near Synthetic Center")]
    [InlineData("guest", "Trả lời bằng tiếng Việt: tìm bãi ô tô gần Điểm Tổng Hợp Alpha")]
    [InlineData("driver", "Trả lời bằng tiếng Việt: tìm bãi ô tô gần Điểm Tổng Hợp Alpha")]
    public async Task LanguagePrefixCannotExposePlaceToProvider(string role, string question)
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var provider = AssistantPrivacyBoundaryTests.Provider(calls);
        using var logs = new AssistantPrivacyLogs();
        using var owner = new KnowledgeChatProviderTransport((_, _) => throw new InvalidOperationException("A mapped place must be chosen first."));
        await using var host = await Start(role, provider, ownerRead: owner, logs: logs);
        var result = role == "guest" ? await Data(await host.PostGuest(question))
            : (await Data(await host.PostChat(await host.OpenConversation(), question, 0))).GetProperty("answer");
        Assert.Empty(calls);
        Assert.Equal("clarification", result.GetProperty("outcome").GetString());
        Assert.False(SmartParking.IoTService.Application.Assistant.Knowledge.ProviderPrivacy.CanSendQuestion(question));
        Assert.DoesNotContain(logs.Lines, line => line.Contains("Synthetic Center") || line.Contains("Điểm Tổng Hợp Alpha"));
        Assert.Contains(logs.Lines, line => line.Contains("ProviderCalls: 0"));
    }

    [Theory]
    [InlineData("vi", "tìm bãi ô tô radius=0.1", "mở rộng bán kính")]
    [InlineData("en", "find car parking radius=0.1", "expanding the search radius")]
    public async Task DriverEmptySearchSuggestsWideningWithoutCallingProvider(string locale, string question, string guidance)
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var provider = AssistantPrivacyBoundaryTests.Provider(calls);
        var reads = 0;
        using var owner = new KnowledgeChatProviderTransport((request, _) =>
        {
            reads++;
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal("/api/parking-search", request.RequestUri!.AbsolutePath);
            Assert.Contains("radiusKm=0.1", request.RequestUri.Query);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new
                { success = true, data = new ParkingSearchPage([], null, DateTimeOffset.UtcNow) }) });
        });
        await using var host = await Start("driver", provider, ownerRead: owner, configuration: new Dictionary<string, string?>
        {
            ["Assistant:Reads:Search:Enabled"] = "true", ["Assistant:Reads:Search:Origin"] = "https://synthetic-search.invalid",
            ["Assistant:Reads:Search:MaxAgeSeconds"] = "60", ["Assistant:Reads:Search:ClockSkewSeconds"] = "5"
        });
        var conversation = await host.OpenConversation(locale);
        var result = await Data(await host.PostChat(conversation, question, 0,
            origin: new SearchOrigin(11.234567m, 106.765432m, "manual")));
        var answer = result.GetProperty("answer");
        Assert.Equal("empty", answer.GetProperty("outcome").GetString());
        Assert.Contains(guidance, answer.GetProperty("content").GetString());
        Assert.Empty(answer.GetProperty("cards").EnumerateArray());
        Assert.Equal(1, reads);
        Assert.Empty(calls);
    }

    [Theory]
    [InlineData("tìm bãi ô tô gần Điểm Tổng Hợp Alpha", "Điểm Tổng Hợp Alpha", "tìm bãi ô tô")]
    [InlineData("bai o to quanh Diem Tong Hop Alpha", "Diem Tong Hop Alpha", "bai o to")]
    [InlineData("Tìm bãi gần Synthetic, không ngay bây giờ", "Synthetic", "Tìm bãi không ngay bây giờ")]
    [InlineData("parking near Synthetic Tower 81", "Synthetic Tower 81", "find parking")]
    [InlineData("find car parking near Synthetic Center under 50000d nearest", "Synthetic Center", "find car parking under 50000d nearest")]
    [InlineData("bãi ô tô còn chỗ ở Địa Điểm Alpha dưới 50.000đ, gần nhất trước", "Địa Điểm Alpha", "bãi ô tô còn chỗ dưới 50.000đ, gần nhất trước")]
    public void PlaceIsBoundedAndRemovedFromContinuation(string text, string place, string resume)
    {
        var parsed = Assert.IsType<ParkingPlaceRequest>(ParkingPlaceRequest.Parse(text));
        Assert.Equal(place, parsed.Query); Assert.Equal(resume, parsed.SearchMessage);
        Assert.DoesNotContain(place, parsed.SearchMessage);
        Assert.DoesNotContain(place, parsed.ToString());
    }

    [Theory]
    [InlineData("bãi đóng cửa thì sao")]
    [InlineData("gần đây có chính sách gì")]
    [InlineData("Bãi đề nghị một ô đỗ thay thế. Nếu chấp nhận thì đề nghị còn hiệu lực không?")]
    public void FaqDoesNotBecomeLiveSearch(string text)
    {
        Assert.False(ParkingSearchParser.IsRequest(text));
        Assert.Null(ParkingPlaceRequest.Parse(text));
    }

    [Theory]
    [InlineData("guest", "llm", false)]
    [InlineData("guest", "legacy", false)]
    [InlineData("driver", "llm", false)]
    [InlineData("driver", "legacy", true)]
    [InlineData("driver", "llm", true)]
    public async Task PlaceActionNeverCallsProviderOrSearchEvenWithOldOrigin(string role, string pipeline, bool oldOrigin)
    {
        const string place = "Điểm Tổng Hợp Alpha";
        var calls = new ConcurrentQueue<JsonElement>();
        using var provider = AssistantPrivacyBoundaryTests.Provider(calls);
        using var logs = new AssistantPrivacyLogs();
        using var owner = new KnowledgeChatProviderTransport((_, _) => throw new InvalidOperationException("Must select place first."));
        await using var host = await Start(role, provider, pipeline, ownerRead: owner, logs: logs);
        var text = "tìm bãi ô tô gần " + place + " từ 8h đến 10h mai gần nhất";
        var id = role == "driver" ? await host.OpenConversation("vi") : Guid.Empty;
        var result = role == "guest" ? await Data(await host.PostGuest(text)) : await Data(await host.PostChat(id, text, 0,
            origin: oldOrigin ? new SearchOrigin(11.234567m, 106.765432m, "gps") : null));
        var answer = role == "guest" ? result : result.GetProperty("answer");
        Assert.Equal("clarification", answer.GetProperty("outcome").GetString());
        var action = Assert.Single(answer.GetProperty("actions").EnumerateArray());
        Assert.Equal("origin_place_query", action.GetProperty("type").GetString());
        Assert.Equal(place, action.GetProperty("query").GetString());
        var resume = action.GetProperty("searchMessage").GetString()!;
        Assert.DoesNotContain(place, resume);
        var query = Assert.IsType<ParkingSearch>(ParkingSearchParser.Parse(resume, new(11.234567m, 106.765432m, "manual"), host.Now).Query);
        Assert.Equal("CAR", query.VehicleType); Assert.Equal("distance", query.Sort); Assert.NotNull(query.EndAt);
        Assert.Empty(calls);
        if (role == "driver" && pipeline == "llm")
        {
            await Data(await host.PostChat(id, "Which vehicle types does SmartPark support?", result.GetProperty("revision").GetInt64()));
            var payload = Assert.Single(calls);
            Assert.Empty(payload.GetProperty("history").EnumerateArray());
            Assert.DoesNotContain(place, payload.GetRawText());
        }
        Assert.DoesNotContain(logs.Lines, line => line.Contains(place) || line.Contains(text));
        Assert.Contains(logs.Lines, line => line.Contains("ProviderCalls: 0"));
    }

    [Theory]
    [InlineData("guest")]
    [InlineData("driver")]
    public async Task CoordinateOrSecretNeverBecomesGeocodingAction(string role)
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var provider = AssistantPrivacyBoundaryTests.Provider(calls);
        await using var host = await Start(role, provider);
        var id = role == "driver" ? await host.OpenConversation() : Guid.Empty;
        long revision = 0;
        foreach (var text in new[] { "find car parking near 11.234567,106.765432", "find car parking near Synthetic password=synthetic-secret-only" })
        {
            var result = role == "guest" ? await Data(await host.PostGuest(text)) : await Data(await host.PostChat(id, text, revision));
            var answer = role == "guest" ? result : result.GetProperty("answer");
            if (role == "driver") revision = result.GetProperty("revision").GetInt64();
            Assert.Equal("clarification", answer.GetProperty("outcome").GetString());
            Assert.Empty(answer.GetProperty("actions").EnumerateArray());
        }
        Assert.Empty(calls);
    }

    [Fact]
    public async Task GuestPublicOriginSearchUsesNoBearerAndOnlyCanonicalGet()
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var provider = AssistantPrivacyBoundaryTests.Provider(calls);
        var reads = 0;
        using var owner = new KnowledgeChatProviderTransport((request, _) =>
        {
            reads++;
            Assert.Equal(HttpMethod.Get, request.Method); Assert.Null(request.Headers.Authorization);
            Assert.Equal("/api/parking-search", request.RequestUri!.AbsolutePath);
            Assert.Contains("lat=11.234567", request.RequestUri.Query);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new
                { success = true, data = new ParkingSearchPage([], null, DateTimeOffset.UtcNow) }) });
        });
        await using var host = await Start("guest", provider, ownerRead: owner, configuration: new Dictionary<string, string?>
        {
            ["Assistant:Reads:Search:Enabled"] = "true", ["Assistant:Reads:Search:Origin"] = "https://synthetic-search.invalid",
            ["Assistant:Reads:Search:MaxAgeSeconds"] = "60", ["Assistant:Reads:Search:ClockSkewSeconds"] = "5"
        });
        var answer = await Data(await host.PostGuestWith("find car parking", null, new { origin = new SearchOrigin(11.234567m, 106.765432m, "manual") }));
        Assert.Equal("empty", answer.GetProperty("outcome").GetString()); Assert.Equal(1, reads); Assert.Empty(calls);
    }

    [Theory]
    [InlineData("guest", "llm")]
    [InlineData("driver", "llm")]
    [InlineData("guest", "legacy")]
    [InlineData("driver", "legacy")]
    public async Task PolicyWordsInPlaceAndOverlongPlaceNeverUseProviderOrOldGps(string role, string pipeline)
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var provider = AssistantPrivacyBoundaryTests.Provider(calls);
        using var owner = new KnowledgeChatProviderTransport((_, _) => throw new InvalidOperationException("Old GPS must not be used."));
        using var logs = new AssistantPrivacyLogs();
        await using var host = await Start(role, provider, pipeline, ownerRead: owner, logs: logs);
        var id = role == "driver" ? await host.OpenConversation() : Guid.Empty;
        long revision = 0;
        foreach (var name in new[] { "Synthetic Police Museum", "Synthetic Policy Center", "Mê Synthetic Policy Center", "Điểm Chính Sách Alpha", new string('A', 101) })
        {
            var question = "find car parking near " + name;
            Assert.True(ParkingSearchParser.IsRequest(question));
            var result = role == "guest"
                ? await Data(await host.PostGuestWith(question, null, new { origin = new SearchOrigin(11.234567m, 106.765432m, "gps") }))
                : await Data(await host.PostChat(id, question, revision, origin: new(11.234567m, 106.765432m, "gps")));
            var answer = role == "guest" ? result : result.GetProperty("answer");
            if (role == "driver") revision = result.GetProperty("revision").GetInt64();
            Assert.Equal("clarification", answer.GetProperty("outcome").GetString());
            if (name.Length > 100) Assert.Empty(answer.GetProperty("actions").EnumerateArray());
            else Assert.Equal(name, Assert.Single(answer.GetProperty("actions").EnumerateArray()).GetProperty("query").GetString());
            Assert.Empty(calls);
            Assert.DoesNotContain(logs.Lines, line => line.Contains(name) || line.Contains(question));
        }
    }
    [Theory]
    [InlineData("guest", "llm")]
    [InlineData("driver", "llm")]
    [InlineData("guest", "legacy")]
    [InlineData("driver", "legacy")]
    public async Task UnsupportedQualifierBeforePlaceIsAlsoContainedWithoutProvider(string role, string pipeline)
    {
        const string question = "find car parking monthly near Synthetic Center";
        var calls = new ConcurrentQueue<JsonElement>();
        using var provider = AssistantPrivacyBoundaryTests.Provider(calls);
        using var logs = new AssistantPrivacyLogs();
        await using var host = await Start(role, provider, pipeline, logs: logs);
        Assert.False(SmartParking.IoTService.Application.Assistant.Knowledge.ProviderPrivacy.CanSendQuestion(question));
        var result = role == "guest" ? await Data(await host.PostGuest(question))
            : (await Data(await host.PostChat(await host.OpenConversation(), question, 0))).GetProperty("answer");
        Assert.Equal("clarification", result.GetProperty("outcome").GetString());
        Assert.Empty(calls);
        Assert.DoesNotContain(logs.Lines, line => line.Contains("Synthetic Center"));
        Assert.Contains(logs.Lines, line => line.Contains("ProviderCalls: 0"));
    }

}
