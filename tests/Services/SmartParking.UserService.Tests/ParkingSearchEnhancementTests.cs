using System.Text.Json;
using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.UserService.Tests;

public sealed class ParkingSearchEnhancementTests
{
    private const string Search = "/api/parking-search?lat=10.123456&lon=106&vehicleType=CAR";

    [Fact]
    public async Task KeywordMatchesPublishedNamesBeforeOwnerReads()
    {
        await using var host = await SearchTestHost.Start(capacityMode: "known");
        host.Owners.FarName = "Bãi đỗ Ánh";
        host.Owners.NearName = "Nhà xe";
        var rows = (await host.Data(Search + "&keyword=%20BAI%20DO%20anh%20")).GetProperty("items");
        Assert.Equal(ParkingSearchHttpTests.Far, Assert.Single(rows.EnumerateArray()).GetProperty("siteId").GetGuid());
        Assert.Equal(1, host.Owners.CandidateCalls);
        Assert.Equal(1, host.Owners.PriceCalls);
        var empty = (await host.Data(Search + "&keyword=%20%20")).GetProperty("items");
        Assert.Equal(2, empty.GetArrayLength());
        Assert.Empty((await host.Data(Search + "&keyword=unmatched")).GetProperty("items").EnumerateArray());
        Assert.Equal(2, host.Owners.PriceCalls);
        await host.Error(Search + "&keyword=" + new string('x', 101), 400);
        await host.Error(Search + "&sort=popular", 400);
    }

    [Fact]
    public async Task PriceSortUsesKnownZeroThenUnknownAndBindsFilters()
    {
        await using var host = await SearchTestHost.Start(capacityMode: "known");
        var path = Search + "&sort=price&limit=1";
        var first = (await host.Data(path)).GetProperty("items")[0];
        Assert.Equal(ParkingSearchHttpTests.Near, first.GetProperty("siteId").GetGuid());
        var cursor = Uri.EscapeDataString((await host.Data(path)).GetProperty("nextCursor").GetString()!);
        var next = path + "&cursor=" + cursor;
        Assert.Equal(ParkingSearchHttpTests.Far, (await host.Data(next)).GetProperty("items")[0].GetProperty("siteId").GetGuid());
        await host.Error(next + "&keyword=changed", 400);
        await host.Error(next.Replace("sort=price", "sort=availability"), 400);
        host.Owners.FarPrice = 0;
        await host.Error(next, 409);
        var newFirst = (await host.Data(path)).GetProperty("items")[0];
        Assert.Equal(0, newFirst.GetProperty("price").GetProperty("amountVnd").GetInt64());
    }

    [Fact]
    public async Task AvailabilitySortUsesKnownCountsAndIgnoresUnrelatedPriceChanges()
    {
        await using var host = await SearchTestHost.Start(capacityMode: "known");
        var path = Search + "&sort=availability&limit=1";
        var page = await host.Data(path);
        Assert.Equal(ParkingSearchHttpTests.Far, page.GetProperty("items")[0].GetProperty("siteId").GetGuid());
        var cursor = Uri.EscapeDataString(page.GetProperty("nextCursor").GetString()!);
        host.Owners.NearPrice = 0;
        Assert.Equal(ParkingSearchHttpTests.Near, (await host.Data(path + "&cursor=" + cursor))
            .GetProperty("items")[0].GetProperty("siteId").GetGuid());
        host.CapacitySource!.CountOverride = 0;
        await host.Error(path + "&cursor=" + cursor, 409);
        Assert.Empty((await host.Data(Search + "&availableOnly=true")).GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task PriceSortIgnoresAvailabilityChangesAndIntervalUsesTotalEstimate()
    {
        await using var host = await SearchTestHost.Start(capacityMode: "known");
        var path = Search + "&sort=price&limit=1";
        var page = await host.Data(path);
        var cursor = Uri.EscapeDataString(page.GetProperty("nextCursor").GetString()!);
        host.CapacitySource!.CountOverride = 0;
        Assert.Equal(ParkingSearchHttpTests.Far, (await host.Data(path + "&cursor=" + cursor))
            .GetProperty("items")[0].GetProperty("siteId").GetGuid());
        var interval = Search + "&sort=price&startAt=2031-01-01T01:00:00Z&endAt=2031-01-01T02:00:00Z";
        Assert.Equal("estimate", (await host.Data(interval)).GetProperty("items")[0]
            .GetProperty("price").GetProperty("kind").GetString());
    }

    [Fact]
    public async Task EqualRankingValuesUseDistanceThenSiteId()
    {
        await using var host = await SearchTestHost.Start(capacityMode: "known");
        host.Owners.FarPrice = host.Owners.NearPrice;
        host.Owners.FarLatitude = 10.123456m;
        var prices = (await host.Data(Search + "&sort=price")).GetProperty("items");
        Assert.Equal(ParkingSearchHttpTests.Far, prices[0].GetProperty("siteId").GetGuid());
        host.CapacitySource!.CountOverride = 0;
        var availability = (await host.Data(Search + "&sort=availability")).GetProperty("items");
        Assert.Equal(ParkingSearchHttpTests.Far, availability[0].GetProperty("siteId").GetGuid());
    }

    [Fact]
    public async Task MixedQualitiesRankByConfirmedCapacityAndBindEveryMatch()
    {
        await using var host = await SearchTestHost.Start(capacityMode: "batches");
        var source = host.CapacitySource!;
        Guid Site(int id) => Guid.Parse($"00000000-0000-0000-0000-{id:D12}");
        source.MeasureOverride = AvailabilityMeasure.Unknown;
        source.Measures[Site(1)] = AvailabilityMeasure.AtLeast(48);
        source.Measures[Site(2)] = AvailabilityMeasure.Known(49);
        source.Measures[Site(3)] = AvailabilityMeasure.AtLeast(55);
        source.Measures[Site(4)] = AvailabilityMeasure.AtLeast(0);
        source.Measures[Site(5)] = AvailabilityMeasure.Known(0);
        var path = Search + "&sort=availability";
        var items = (await host.Data(path + "&limit=6")).GetProperty("items");
        Assert.Equal(new[] { Site(3), Site(2), Site(1), Site(4), Site(5), Site(6) },
            items.EnumerateArray().Select(i => i.GetProperty("siteId").GetGuid()));
        var filtered = (await host.Data(path + "&availableOnly=true")).GetProperty("items");
        Assert.Equal(3, filtered.GetArrayLength());
        var paging = path + "&availableOnly=true&limit=1";
        var cursor = (await host.Data(paging)).GetProperty("nextCursor").GetString()!;
        Assert.Equal(55L, host.ReadCursor(cursor).Primary);
        var next = paging + "&cursor=" + Uri.EscapeDataString(cursor);
        host.Clock.Now = host.Clock.Now.AddSeconds(10);
        host.Owners.FarPrice = 100;
        Assert.Equal(Site(2), (await host.Data(next)).GetProperty("items")[0].GetProperty("siteId").GetGuid());
        source.Measures[Site(2)] = AvailabilityMeasure.AtLeast(49);
        await host.Error(next, 409, "SEARCH_CHANGED");
        source.Measures[Site(2)] = AvailabilityMeasure.Known(49);
        source.Measures[Site(1)] = AvailabilityMeasure.Unknown;
        await host.Error(next, 409, "SEARCH_CHANGED");
    }

    [Fact]
    public async Task PriceDigestTracksFilteredMembershipAndDistanceUsesLiveKeyset()
    {
        await using var host = await SearchTestHost.Start(capacityMode: "known");
        host.Owners.CloseNear = false;
        var source = host.CapacitySource!;
        source.MeasureOverride = AvailabilityMeasure.Known(2);
        var path = Search + "&availableOnly=true&limit=1";
        var price = path + "&sort=price";
        var priceCursor = (await host.Data(price)).GetProperty("nextCursor").GetString()!;
        var distanceCursor = (await host.Data(path)).GetProperty("nextCursor").GetString()!;
        var nextPrice = price + "&cursor=" + Uri.EscapeDataString(priceCursor);
        var nextDistance = path + "&cursor=" + Uri.EscapeDataString(distanceCursor);
        source.Measures[ParkingSearchHttpTests.Far] = AvailabilityMeasure.AtLeast(2);
        Assert.Single((await host.Data(nextPrice)).GetProperty("items").EnumerateArray());
        source.Measures[ParkingSearchHttpTests.Far] = AvailabilityMeasure.AtLeast(0);
        await host.Error(nextPrice, 409, "SEARCH_CHANGED");
        Assert.Empty((await host.Data(nextDistance)).GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task KeywordCombinesWithRadiusAndMotorcycleCategory()
    {
        await using var host = await SearchTestHost.Start(capacityMode: "known");
        host.Owners.FarName = "Bãi đỗ Ánh";
        host.Owners.NearName = "Nhà xe";
        Assert.Empty((await host.Data(Search + "&keyword=bai%20do%20anh&radiusKm=0.1"))
            .GetProperty("items").EnumerateArray());
        var motorcycle = Search.Replace("vehicleType=CAR", "vehicleType=MOTORCYCLE");
        var rows = (await host.Data(motorcycle + "&keyword=bai%20do%20anh")).GetProperty("items");
        Assert.Equal(ParkingSearchHttpTests.Far, Assert.Single(rows.EnumerateArray()).GetProperty("siteId").GetGuid());
        Assert.Equal(JsonValueKind.Null, rows[0].GetProperty("availability").GetProperty("availableCount").ValueKind);
    }
}
