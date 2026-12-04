using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using SmartParking.IoTService.Application.Assistant.Authorization;
using SmartParking.IoTService.Application.Assistant.Chat;
using SmartParking.IoTService.Infrastructure.Assistant;

namespace SmartParking.IoTService.Tests;

public sealed class SearchOwnerValidationTests
{
    internal static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-11-06T03:00:00Z");
    private static readonly Guid First = Guid.Parse("11111111-1111-4111-8111-111111111111");

    [Theory]
    [InlineData("old-page")] [InlineData("future-page")] [InlineData("old-site")]
    [InlineData("inconsistent-price-time")] [InlineData("inconsistent-capacity-time")]
    [InlineData("wrong-filter")] [InlineData("unknown-price-filter")]
    public async Task MalformedPublicOwnerEvidenceFailsWithoutPrivateCredential(string scenario)
    {
        var row = Row();
        var page = new ParkingSearchPage([row], null, Now);
        var query = new ParkingSearch(10, 105, "CAR", 5, false, null, null, null, null, null);
        switch (scenario)
        {
            case "old-page": page = page with { AsOf = Now.AddSeconds(-61) }; break;
            case "future-page": page = page with { AsOf = Now.AddSeconds(3) }; break;
            case "old-site": page = page with { Items = [row with { SourceAsOf = row.SourceAsOf with { Facility = Now.AddSeconds(-61) } }] }; break;
            case "inconsistent-price-time":
                page = page with { Items = [row with { Price = new("tariff", 10000, "hour", 1, Now),
                    FieldStatus = row.FieldStatus with { Price = new("fresh", null) }, SourceAsOf = row.SourceAsOf with { Payment = Now.AddSeconds(-1) } }] };
                break;
            case "inconsistent-capacity-time":
                page = page with { Items = [row with { Availability = new("current", 0, Now, null),
                    FieldStatus = row.FieldStatus with { Availability = new("fresh", null) }, SourceAsOf = row.SourceAsOf with { Operations = Now.AddSeconds(-1) } }] };
                break;
            case "wrong-filter": query = query with { LotType = "basement" }; break;
            case "unknown-price-filter": query = query with { MinTotalVnd = 0, StartAt = Now, EndAt = Now.AddHours(1) };
                page = page with { Items = [row with { Availability = row.Availability with { Kind = "interval" } }] }; break;
        }
        var transport = new SearchValidationTransport(page);
        await using var provider = Services(transport);
        var client = provider.GetRequiredService<IOwnerReadTools>();
        var failure = await Assert.ThrowsAsync<OwnerReadFailure>(() => client.Search(query, null, CancellationToken.None));
        Assert.Equal("dependency_unavailable", failure.Code);
        Assert.Equal(1, transport.Calls);
    }

    [Fact]
    public async Task ExactAgeAndFutureSkewBoundsAreAccepted()
    {
        var row = Row() with { SourceAsOf = Row().SourceAsOf with { Facility = Now.AddSeconds(-60) } };
        var transport = new SearchValidationTransport(new([row], null, Now.AddSeconds(2)));
        await using var provider = Services(transport);
        var page = await provider.GetRequiredService<IOwnerReadTools>()
            .Search(new(10, 105, "CAR", 5, false, null, null, null, null, null), null, CancellationToken.None);
        Assert.Single(page.Items);
    }

    [Theory]
    [InlineData("price")]
    [InlineData("availability")]
    [InlineData("distance")]
    public async Task S06S16ServerOrderIsPreservedIncludingZeroAndUnknown(string sort)
    {
        var row = Row();
        var far = row with { DistanceMeters = 200, Availability = new("current", 0, Now, null),
            FieldStatus = row.FieldStatus with { Availability = new("fresh", null), Price = new("fresh", null) },
            SourceAsOf = new(Now, Now, Now), Price = new("tariff", 0, "hour", 1, Now) };
        var near = row with { SiteId = Guid.Parse("22222222-2222-4222-8222-222222222222") };
        var transport = new SearchValidationTransport(new([far, near], "opaque", Now));
        await using var provider = Services(transport);
        var page = await provider.GetRequiredService<IOwnerReadTools>().Search(
            new(10, 105, "CAR", 5, false, null, null, null, null, null, "Bến Đỗ", sort), null, CancellationToken.None);
        Assert.Equal(new[] { far.SiteId, near.SiteId }, page.Items.Select(s => s.SiteId));
        var sent = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(transport.Path!.Query);
        Assert.Equal("19", sent["limit"]); Assert.Equal(sort, sent["sort"]); Assert.Equal("Bến Đỗ", sent["keyword"]);
    }

    [Theory]
    [InlineData("current", "CAR", "unknown")]
    [InlineData("current", "MOTORCYCLE", "unknown")]
    [InlineData("interval", "CAR", "stale")]
    public async Task S09S12S17FreshCatalogueWithNullOrStaleFieldsStillDisplays(string mode, string category, string freshness)
    {
        var row = Row() with { SupportedVehicleTypes = [category], Availability = new(mode, null, Now.AddSeconds(-61), freshness),
            SourceAsOf = new(Now, Now.AddSeconds(-61), Now.AddSeconds(-61)),
            FieldStatus = new(new("fresh", null), new(freshness, freshness), new("stale", "stale")) };
        var transport = new SearchValidationTransport(new([row], null, Now));
        await using var provider = Services(transport);
        var page = await provider.GetRequiredService<IOwnerReadTools>().Search(
            new(10, 105, category, 5, false, null, mode == "interval" ? Now : null, mode == "interval" ? Now.AddHours(1) : null, null, null), null, CancellationToken.None);
        Assert.Null(Assert.Single(page.Items).Availability.AvailableCount); Assert.Null(page.Items[0].Price);
    }

    [Theory]
    [InlineData("duplicate")]
    [InlineData("negative")]
    [InlineData("category")]
    [InlineData("radius")]
    [InlineData("mode")]
    [InlineData("stale-catalogue")]
    [InlineData("wrong-unit")]
    [InlineData("available-only")]
    public async Task S18DefensiveValidationRemains(string scenario)
    {
        var row = Row(); var query = new ParkingSearch(10, 105, "CAR", 5, false, null, null, null, null, null);
        var rows = new[] { row };
        switch (scenario)
        {
            case "duplicate": rows = [row, row]; break;
            case "negative": rows = [row with { Availability = new("current", -1, Now, null) }]; break;
            case "category": rows = [row with { SupportedVehicleTypes = ["MOTORCYCLE"] }]; break;
            case "radius": rows = [row with { DistanceMeters = 5001 }]; break;
            case "mode": rows = [row with { Availability = row.Availability with { Kind = "interval" } }]; break;
            case "stale-catalogue": rows = [row with { FieldStatus = row.FieldStatus with { Facility = new("stale", "stale") } }]; break;
            case "wrong-unit": rows = [row with { Price = new("tariff", 10, "total", 1, Now), FieldStatus = row.FieldStatus with { Price = new("fresh", null) } }]; break;
            case "available-only": query = query with { AvailableOnly = true }; break;
        }
        await using var provider = Services(new(new(rows, null, Now)));
        Assert.Equal("dependency_unavailable", (await Assert.ThrowsAsync<OwnerReadFailure>(() => provider.GetRequiredService<IOwnerReadTools>().Search(query, null, CancellationToken.None))).Code);
    }

    [Theory]
    [InlineData("exact", 3, 3, null, false, true)]
    [InlineData("lowerBound", null, 3, null, true, true)]
    [InlineData("lowerBound", null, 0, null, false, true)]
    [InlineData("lowerBound", null, 0, null, true, false)]
    [InlineData("exact", 0, 0, "closed", false, true)]
    [InlineData("exact", 0, 0, "closed", true, false)]
    [InlineData("exact", 3, 2, null, false, false)]
    [InlineData("lowerBound", 3, 3, null, false, false)]
    [InlineData("lowerBound", null, -1, null, false, false)]
    [InlineData("unknown", null, null, "unknown", false, true)]
    [InlineData("unknown", null, 3, "unknown", false, false)]
    [InlineData("invented", 3, 3, null, false, false)]
    [InlineData("exact", 3, 3, "closed", false, false)]
    public async Task SixFieldAvailabilityPreservesBoundsClosureAndPositiveFilter(string quality,
        int? exact, int? minimum, string? reason, bool availableOnly, bool accepted)
    {
        var known = quality is "exact" or "lowerBound";
        var row = Row() with {
            Availability = new("current", exact, Now, reason, minimum, quality),
            SourceAsOf = new(Now, reason == "closed" ? null : Now, Now),
            FieldStatus = Row().FieldStatus with { Availability = new(known ? "fresh" : "unknown", known ? null : "unknown") }
        };
        await using var provider = Services(new(new([row], null, Now)));
        var search = provider.GetRequiredService<IOwnerReadTools>().Search(
            new(10, 105, "CAR", 5, availableOnly, null, null, null, null, null), null, default);
        if (accepted) Assert.Equal(minimum, Assert.Single((await search).Items).Availability.MinimumAvailableCount);
        else Assert.Equal("dependency_unavailable", (await Assert.ThrowsAsync<OwnerReadFailure>(() => search)).Code);
    }

    [Theory]
    [InlineData("stale-count")]
    [InlineData("different-operation-time")]
    [InlineData("closure-with-operation-time")]
    public async Task SixFieldAvailabilityRejectsInvalidProvenance(string scenario)
    {
        var row = Row() with {
            Availability = new("current", null, Now, null, 3, "lowerBound"),
            SourceAsOf = new(Now, Now, Now),
            FieldStatus = Row().FieldStatus with { Availability = new("fresh", null) }
        };
        row = scenario switch {
            "stale-count" => row with { Availability = row.Availability with { AsOf = Now.AddSeconds(-61) } },
            "different-operation-time" => row with { SourceAsOf = row.SourceAsOf with { Operations = Now.AddSeconds(-1) } },
            _ => row with { Availability = new("current", 0, Now, "closed", 0, "exact") }
        };
        await using var provider = Services(new(new([row], null, Now)));
        Assert.Equal("dependency_unavailable", (await Assert.ThrowsAsync<OwnerReadFailure>(() =>
            provider.GetRequiredService<IOwnerReadTools>().Search(new(10, 105, "CAR", 5, false, null, null, null, null, null), null, default))).Code);
    }

    private static ParkingSummary Row() => new(First, "Synthetic", "Synthetic", 10, 105, 10, "outdoor", ["CAR"],
        new("current", null, null, "unknown"), null, new(Now, null, Now),
        new(new("fresh", null), new("unknown", "unknown"), new("unknown", "not_configured")));

    private static ServiceProvider Services(SearchValidationTransport transport)
    {
        var services = new ServiceCollection();
        services.AddDataProtection();
        services.AddSingleton<TimeProvider>(new SearchValidationClock());
        services.AddSingleton<ICurrentActor>(new SearchValidationActor());
        services.AddSingleton(new ReadToolOptions(false, false, true, 60, 2));
        services.AddSingleton<IHttpContextAccessor>(new HttpContextAccessor { HttpContext = new DefaultHttpContext() });
        services.AddHttpClient("assistant-parking-search", c => c.BaseAddress = new Uri("https://synthetic.invalid"))
            .RemoveAllLoggers().ConfigurePrimaryHttpMessageHandler(() => transport);
        services.AddTransient<IOwnerReadTools, OwnerReadClient>();
        var provider = services.BuildServiceProvider();
        provider.GetRequiredService<IHttpContextAccessor>().HttpContext!.Request.Headers.Authorization = "Bearer PRIVATE-CREDENTIAL";
        return provider;
    }



}
