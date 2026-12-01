using System.Collections.Concurrent;
using System.Text.Json;
using System.Net;
using SmartParking.IoTService.Application.Assistant.Chat;
using static SmartParking.IoTService.Tests.KnowledgeChatPipelineHost;

namespace SmartParking.IoTService.Tests;

public sealed class AssistantRound2RoutingTests
{
    [Fact]
    public async Task PublishedBookingParaphrasesKeepContainment()
    {
        const string relative = "docs/03-design/ai/smartparkdocker/knowledge/0.4.1/smartpark-knowledge.md";
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, relative))) root = root.Parent;
        Assert.NotNull(root);
        var knowledge = await new SmartParking.IoTService.Infrastructure.Assistant.Guest.PublicKnowledgeFile(
            Path.GetDirectoryName(Path.Combine(root.FullName, relative))!, TimeProvider.System).ReadAsync(default);
        var method = typeof(ParkingSearchParser).Assembly.GetType("SmartParking.IoTService.Application.Assistant.Knowledge.DemoKnowledgeContainment", true)!
            .GetMethod("Reply", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        foreach (var question in new[] { "Cách đặt chỗ?", "Đặt chỗ trước tối đa mấy ngày?", "Đặt chỗ trước tối đa bao nhiêu ngày?", "Đặt chỗ tối thiểu 15 phút đúng không?", "Toi muon giu mot cho gui xe thi lam sao", "How many days ahead can I book a parking spot?", "reserve a spot" })
            Assert.True(method.Invoke(null, [Guid.NewGuid(), question, false, knowledge, null]) is not null, question);
    }
    [Theory]
    [InlineData("Chỉ bãi ô tô còn chỗ", "availableOnly=true")]
    [InlineData("Find car parking near me", "vehicleType=CAR")]
    [InlineData("cheapest car parking", "sort=price")]
    public async Task SearchActuallyDispatchesCanonicalPublicGetWithoutProvider(string question, string filter)
    {
        var calls = new ConcurrentQueue<JsonElement>();
        var urls = new ConcurrentQueue<Uri>();
        using var provider = AssistantRound2Provider.Capture(calls);
        using var owner = new KnowledgeChatProviderTransport((request, _) =>
        {
            Assert.Equal(HttpMethod.Get, request.Method); Assert.Null(request.Headers.Authorization);
            urls.Enqueue(request.RequestUri!);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        });
        await using var host = await Start("driver", provider, ownerRead: owner, configuration: new Dictionary<string, string?>
        {
            ["Assistant:Reads:Search:Enabled"] = "true", ["Assistant:Reads:Search:Origin"] = "https://synthetic-search.invalid",
            ["Assistant:Reads:Search:MaxAgeSeconds"] = "60", ["Assistant:Reads:Search:ClockSkewSeconds"] = "2"
        });
        await Data(await host.PostChat(await host.OpenConversation(), question, 0, origin: new(10.123456m, 105.654321m, "gps")));
        var url = Assert.Single(urls); Assert.Equal("/api/parking-search", url.AbsolutePath);
        Assert.Contains("lat=10.123456", url.Query); Assert.Contains("lon=105.654321", url.Query);
        Assert.Contains(filter, url.Query); Assert.Empty(calls);
    }

    [Fact]
    public void SearchWithoutCategoryStillAsksForVehicle() =>
        Assert.Contains("vehicle", ParkingSearchParser.Parse("parking near me", new(10.123456m, 105.654321m, "gps"), DateTimeOffset.UtcNow).Problems);

    [Theory]
    [InlineData("Chỉ bãi ô tô còn chỗ", "CAR", null, true)]
    [InlineData("bãi ô tô còn chỗ", "CAR", null, true)]
    [InlineData("Find car parking near me", "CAR", null, false)]
    [InlineData("search motorcycle parking nearby", "MOTORCYCLE", null, false)]
    [InlineData("cheapest car parking", "CAR", "price", false)]
    [InlineData("nearest motorcycle parking", "MOTORCYCLE", "distance", false)]
    [InlineData("most available car parking", "CAR", "availability", false)]
    [InlineData("Tìm bãi tên Minh Huy ô tô", "CAR", null, false)]
    public void NaturalSearchHasExactCategorySortAndAvailability(string question, string category, string? sort, bool available)
    {
        Assert.True(ParkingSearchParser.IsRequest(question));
        var query = Assert.IsType<ParkingSearch>(ParkingSearchParser.Parse(question, new(10.123456m, 105.654321m, "gps"), DateTimeOffset.UtcNow).Query);
        Assert.Equal(category, query.VehicleType); Assert.Equal(sort, query.Sort); Assert.Equal(available, query.AvailableOnly);
        Assert.Contains("origin", ParkingSearchParser.Parse(question, null, DateTimeOffset.UtcNow).Problems);
    }

    [Theory]
    [InlineData("Bãi đóng cửa thì gói tháng xử lý sao?")]
    [InlineData("Bãi ô tô có được hoàn tiền không?")]
    [InlineData("Bãi đỗ là gì?")]
    [InlineData("What happens when the parking lot closes?")]
    [InlineData("How does car parking work?")]
    public void PolicyQuestionsNeverDispatchSearch(string question) => Assert.False(ParkingSearchParser.IsRequest(question));

    [Theory]
    [InlineData("guest")]
    [InlineData("driver")]
    [InlineData("owner")]
    [InlineData("operator")]
    [InlineData("admin")]
    public async Task MonthlyPurchaseAndBookingLimitsRespectCurrentRole(string role)
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var provider = AssistantRound2Provider.Capture(calls);
        await using var host = await Start(role, provider);
        var pass = await Ask(host, role, "Muốn mua gói tháng cần gì?");
        var text = pass.GetProperty("content").GetString()!;
        Assert.Contains("My Vehicles", text); Assert.Contains("Booking → Passes", text); Assert.Contains("Driver", text);
        Assert.DoesNotContain("còn chỗ", text);
        foreach (var question in new[] { "Bạn có thể đặt chỗ giúp tôi không?", "Đặt luôn giúp tôi bãi đầu tiên" })
        {
            var answer = await Ask(host, role, question); text = answer.GetProperty("content").GetString()!;
            Assert.Contains("không đặt chỗ", text); Assert.Contains("Search Parking", text);
            if (role != "driver") Assert.Contains("Driver", text);
            Assert.DoesNotContain("Sites", text); Assert.DoesNotContain("đang được cập nhật", text);
        }
        Assert.Empty(calls);
    }

    [Theory]
    [InlineData("guest", "Bị phân sang chỗ khác thì sao?")]
    [InlineData("driver", "Bị phân sang chỗ khác thì sao?")]
    [InlineData("driver", "Bãi đóng cửa thì gói tháng xử lý sao?")]
    public async Task AllocationAndPassClosureRemainFaq(string role, string question)
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var provider = AssistantRound2Provider.Capture(calls);
        await using var host = await Start(role, provider);
        var answer = await Ask(host, role, question);
        Assert.DoesNotContain("đang được cập nhật", answer.GetProperty("content").GetString());
        Assert.Single(calls); Assert.Equal(question, calls.Single().GetProperty("question").GetString());
    }

    private static async Task<JsonElement> Ask(KnowledgeChatPipelineHost host, string role, string question)
    {
        if (role is "guest" or "operator") return await Data(await host.PostGuest(question));
        var page = await Data(await host.Get(Conversations));
        var items = page.GetProperty("items");
        var conversation = items.GetArrayLength() == 0 ? await host.OpenConversation("vi") : items[0].GetProperty("id").GetGuid();
        var revision = items.GetArrayLength() == 0 ? 0 : items[0].GetProperty("revision").GetInt64();
        return (await Data(await host.PostChat(conversation, question, revision))).GetProperty("answer");
    }
}
