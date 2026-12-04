using SmartParking.IoTService.Application.Assistant.Chat;

namespace SmartParking.IoTService.Tests;

public sealed class ParkingSearchParserTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2032-02-28T00:00:00Z");
    private static readonly SearchOrigin Origin = new(10.123456m, 105.654321m, "manual");

    [Theory]
    [InlineData("tìm bãi ô tô gần tôi", "CAR", null, false)]
    [InlineData("tìm bãi xe hơi rẻ nhất", "CAR", "price", false)]
    [InlineData("bãi xe máy nhiều chỗ nhất", "MOTORCYCLE", "availability", false)]
    [InlineData("bãi ô tô còn nhiều chỗ", "CAR", "availability", false)]
    [InlineData("bãi ô tô gần nhất còn chỗ", "CAR", "distance", true)]
    public void S06DeterministicCategoriesAndRanking(string text, string type, string? sort, bool available)
    {
        var query = Assert.IsType<ParkingSearch>(ParkingSearchParser.Parse(text, Origin, Now).Query);
        Assert.Equal(type, query.VehicleType); Assert.Equal(sort, query.Sort); Assert.Equal(available, query.AvailableOnly);
        Assert.Equal(Origin.Latitude, query.Latitude); Assert.Equal(Origin.Longitude, query.Longitude);
        Assert.Null(query.Keyword);
    }

    [Theory]
    [InlineData("tìm bãi tên Bến Đỗ cho ô tô bán kính 3 km", "Bến Đỗ")]
    [InlineData("bãi ben do cho car trong 3 km", "ben do")]
    [InlineData("bãi Đầm Sen cho ô tô trong 3 km", "Đầm Sen")]
    [InlineData("find parking car site named Synthetic cheapest within 3 km", "Synthetic")]
    public void S05NameIsOnlyASubstringFilterAndRetainsRadius(string text, string name)
    {
        var query = Assert.IsType<ParkingSearch>(ParkingSearchParser.Parse(text, Origin, Now).Query);
        Assert.Equal(name, query.Keyword); Assert.Equal(3, query.RadiusKm);
        Assert.Equal(Origin.Latitude, query.Latitude);
    }

    [Theory]
    [InlineData("tìm bãi ô tô từ 8h đến 10h mai", "2032-02-29T08:00:00+07:00", "2032-02-29T10:00:00+07:00")]
    [InlineData("bãi ô tô hôm nay 14h–16h", "2032-02-28T14:00:00+07:00", "2032-02-28T16:00:00+07:00")]
    [InlineData("bãi ô tô từ 2h đến 4h chiều mai", "2032-02-29T14:00:00+07:00", "2032-02-29T16:00:00+07:00")]
    [InlineData("find parking car tomorrow from 2pm to 4pm", "2032-02-29T14:00:00+07:00", "2032-02-29T16:00:00+07:00")]
    [InlineData("find parking car tomorrow from 9:00 pm to 11:00 pm", "2032-02-29T21:00:00+07:00", "2032-02-29T23:00:00+07:00")]
    [InlineData("find parking car tomorrow from 8h30pm to 11hpm", "2032-02-29T20:30:00+07:00", "2032-02-29T23:00:00+07:00")]
    public void S10PairedStayUsesVietnamOffset(string text, string start, string end)
    {
        var query = Assert.IsType<ParkingSearch>(ParkingSearchParser.Parse(text, Origin, Now).Query);
        Assert.Equal(DateTimeOffset.Parse(start), query.StartAt); Assert.Equal(DateTimeOffset.Parse(end), query.EndAt);
        Assert.Equal(TimeSpan.FromHours(7), query.StartAt!.Value.Offset);
    }

    [Theory]
    [InlineData("mai 9h còn chỗ không", "end")]
    [InlineData("tìm bãi ô tô mai 9h", "end")]
    [InlineData("bãi ô tô từ 2h đến 4h mai", "time")]
    [InlineData("bãi ô tô từ 14h đến 16h", "time")]
    [InlineData("bãi ô tô từ 18h đến 16h mai", "range")]
    [InlineData("bãi ô tô from=2032-03-08T08:00:00+07:00 to=2032-03-08T10:00:00+07:00", "range")]
    [InlineData("bãi ô tô from=2032-02-29T08:00:00+07:00 to=2032-03-01T08:01:00+07:00", "range")]
    [InlineData("bãi ô tô from=2032-02-29T08:00:00 to=2032-02-29T10:00:00", "time")]
    [InlineData("bãi ô tô radius=51", "filters")]
    [InlineData("bãi ô tô min=1", "filters")]
    [InlineData("bãi ô tô radius=3 radius=4", "filters")]
    [InlineData("bãi rẻ nhất", "vehicle")]
    [InlineData("find parking car next Friday", "time")]
    [InlineData("bãi ô tô thứ 6", "time")]
    [InlineData("bãi ô tô từ 14h đến 16h sáng mai", "time")]
    [InlineData("bãi ô tô từ 9:3 đến 10:3 mai", "time")]
    [InlineData("bãi ô tô bán kính abc km", "filters")]
    [InlineData("find parking car in two hours", "time")]
    [InlineData("tìm bãi ô tô 2 tiếng nữa", "time")]
    [InlineData("tìm bãi ô tô lúc 9 giờ", "time")]
    public void S11InvalidOrAmbiguousRequestsNeverCreateAQuery(string text, string problem)
    {
        var result = ParkingSearchParser.Parse(text, Origin, Now);
        Assert.True(ParkingSearchParser.IsRequest(text));
        Assert.Null(result.Query); Assert.Contains(problem, result.Problems);
        if (problem == "end") Assert.Contains("đến mấy giờ", result.Clarification(false));
    }

    [Fact]
    public void S15TotalPriceBoundsRequireAStayAndAreNotHourlyTariffs()
    {
        var query = Assert.IsType<ParkingSearch>(ParkingSearchParser.Parse("bãi ô tô từ 8h đến 10h mai tổng tiền từ 20k đến 100k", Origin, Now).Query);
        Assert.Equal(20000, query.MinTotalVnd); Assert.Equal(100000, query.MaxTotalVnd);
        Assert.Null(ParkingSearchParser.Parse("bãi ô tô từ 8h đến 10h mai min=-1", Origin, Now).Query);
        Assert.Null(ParkingSearchParser.Parse("bãi ô tô từ 8h đến 10h mai min=20 max=10", Origin, Now).Query);
    }

    [Theory]
    [InlineData("bãi ô tô từ 8h đến 10h mai dưới 50.000đ", null, 50000L)]
    [InlineData("bãi ô tô từ 8h đến 10h mai từ 20.000 đồng", 20000L, null)]
    [InlineData("bãi ô tô từ 8h đến 10h mai tổng tiền từ 20.000 đồng đến 1.000.000 VNĐ", 20000L, 1000000L)]
    [InlineData("bãi ô tô từ 8h đến 10h mai không quá 50000đ", null, 50000L)]
    public void S15GroupedThousandsAreParsedAsTotalPrice(string text, long? min, long? max)
    {
        var query = Assert.IsType<ParkingSearch>(ParkingSearchParser.Parse(text, Origin, Now).Query);
        Assert.Equal(min, query.MinTotalVnd); Assert.Equal(max, query.MaxTotalVnd);
    }

    [Theory]
    [InlineData("tìm bãi như thế nào?")]
    [InlineData("Tìm bãi thế nào")]
    [InlineData("làm sao để tìm bãi")]
    [InlineData("tìm bãi làm sao vậy")]
    [InlineData("how do I find parking?")]
    public void HowToQuestionsStayFaq(string text) => Assert.False(ParkingSearchParser.IsRequest(text));

    [Fact]
    public void TextCoordinatesCannotReplaceStructuredOriginOrOverrideIt()
    {
        const string old = "find parking car near 11.765432,106.123456";
        var missing = ParkingSearchParser.Parse(old, null, Now);
        Assert.Null(missing.Query); Assert.Contains("origin", missing.Problems);
        var query = Assert.IsType<ParkingSearch>(ParkingSearchParser.Parse(old, Origin, Now).Query);
        Assert.Equal(Origin.Latitude, query.Latitude); Assert.Equal(Origin.Longitude, query.Longitude);
        Assert.DoesNotContain("10.123456", query.ToString());
    }

    [Fact]
    public void ACategoryWordInsideTheSiteNameDoesNotChooseAVehicle()
    {
        Assert.Contains("vehicle", ParkingSearchParser.Parse("bãi tên Car Park", Origin, Now).Problems);
        var query = Assert.IsType<ParkingSearch>(ParkingSearchParser.Parse("tìm bãi ô tô bãi tên Synthetic", Origin, Now).Query);
        Assert.Equal("Synthetic", query.Keyword);
        Assert.NotNull(ParkingSearchParser.Parse("bãi tên Car cho car", Origin, Now).Query);
        Assert.NotNull(ParkingSearchParser.Parse("bãi tên Mai cho ô tô", Origin, Now).Query);
    }
}
