using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SmartParking.OperationService.Domain.Entities;
using SmartParking.OperationService.Domain.Reservations;
using SmartParking.OperationService.Persistence;
using SmartParking.OperationService.Tests;
using Xunit.Abstractions;

namespace SmartParking.UserService.Tests;

public sealed class ParkingSearchProtectionTests(ITestOutputHelper output)
{
    private const string Path = "/api/parking-search?lat=10.123456&lon=106&vehicleType=CAR";

    [Fact]
    public async Task EligibleSitesUseOneCapacityReadPerFacilityBatch()
    {
        await using var host = await SearchTestHost.Start(capacityMode: "batches");
        await host.Data(Path);
        Assert.Equal(new[] { 100, 1 }, host.CapacitySource!.BatchSizes);
        Assert.Equal(2, host.Owners.CandidateCalls);
    }

    [Fact]
    public async Task SignedDeficitRemainsKnownZeroForPublicDiscovery()
    {
        await using var host = await SearchTestHost.Start(capacityMode: "known");
        host.CapacitySource!.CountOverride = -2;
        var items = (await host.Data(Path + "&sort=availability")).GetProperty("items");
        var far = items.EnumerateArray().Single(i => i.GetProperty("siteId").GetGuid() == ParkingSearchHttpTests.Far);
        Assert.Equal(0, far.GetProperty("availability").GetProperty("availableCount").GetInt32());
        Assert.Equal("fresh", far.GetProperty("fieldStatus").GetProperty("availability").GetProperty("freshness").GetString());
        Assert.Empty((await host.Data(Path + "&availableOnly=true")).GetProperty("items").EnumerateArray());
    }

    [Theory]
    [InlineData(false, "exact", 49, 49, 49)]
    [InlineData(false, "lowerBound", 48, null, 48)]
    [InlineData(false, "exact", -2, 0, 0)]
    [InlineData(false, "lowerBound", -2, null, 0)]
    [InlineData(false, "lowerBound", 0, null, 0)]
    [InlineData(true, "exact", 12, 12, 12)]
    [InlineData(true, "exact", 0, 0, 0)]
    [InlineData(true, "lowerBound", 8, null, 8)]
    [InlineData(true, "lowerBound", 0, null, 0)]
    [InlineData(true, "unknown", 0, null, null)]
    [InlineData(false, "unknown", 0, null, null)]
    public async Task ProjectsCanonicalMeasureAndFiltersConfirmedCapacity(bool interval, string quality, int input,
        int? exact, int? minimum)
    {
        await using var host = await SearchTestHost.Start(capacityMode: "known");
        var source = host.CapacitySource!;
        source.EvaluationAge = TimeSpan.FromSeconds(2);
        source.MeasureOverride = quality switch
        {
            "exact" => AvailabilityMeasure.Known(input),
            "lowerBound" => AvailabilityMeasure.AtLeast(input),
            _ => AvailabilityMeasure.Unknown
        };
        var path = interval ? Path + "&startAt=2031-01-01T01:00:00Z&endAt=2031-01-01T02:00:00Z" : Path;
        var items = (await host.Data(path)).GetProperty("items");
        var far = items.EnumerateArray().Single(i => i.GetProperty("siteId").GetGuid() == ParkingSearchHttpTests.Far);
        var stamp = host.Clock.Now - source.EvaluationAge;
        SearchTestHost.AssertAvailability(far, interval ? "interval" : "current", exact, minimum, quality, stamp,
            quality == "unknown" ? "unknown" : null, stamp);
        output.WriteLine(far.GetProperty("availability").GetRawText());
        var filtered = (await host.Data(path + "&availableOnly=true")).GetProperty("items");
        Assert.Equal(minimum > 0 ? 1 : 0, filtered.GetArrayLength());
        if (minimum > 0) Assert.Equal(ParkingSearchHttpTests.Far, filtered[0].GetProperty("siteId").GetGuid());
    }

    [QuoteDatabaseFact]
    public async Task PublicCarCountUsesAcceptedProtectionAndKeepsEarlierStaysBookable()
    {
        var connection = Environment.GetEnvironmentVariable("SMARTPARK_QUOTE_TEST_DB")!;
        await using var db = new ReservationDbContext(new DbContextOptionsBuilder<ReservationDbContext>().UseNpgsql(connection).Options);
        await using var host = await SearchTestHost.Start(capacityMode: "postgres", operationsConnection: connection);
        var now = DateTimeOffset.UtcNow;
        now = now.AddTicks(-(now.UtcTicks % 10));
        var site = ParkingSearchHttpTests.Far;
        var tenant = host.Owners.ProtectionTenant;
        var slot = host.Owners.ProtectionSlots[0];
        var local = new OperationalPolicyRow { Id = Guid.NewGuid(), TenantId = tenant, SiteId = site, Version = 1,
            IsActive = true, ArrivalLateToleranceEnabled = false, CreatedAt = now, UpdatedAt = now, EffectiveFrom = now };
        var booking = new ReservationRow { Id = Guid.NewGuid(), TenantId = tenant, SiteId = site, AccountId = Guid.NewGuid(),
            TargetSlotId = slot, VehicleType = "CAR", Status = "CONFIRMED", CreatedAt = now,
            ExpectedStartTime = now.AddHours(5), ExpectedEndTime = now.AddHours(7),
            AcceptedOperationalPolicySnapshot = """{"Values":{"RESERVATION_PROTECTION_WINDOW":240}}""" };
        await db.Database.OpenConnectionAsync();
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(System.IO.Path.Combine(root.FullName, "SmartParking.slnx"))) root = root.Parent;
        await using var seed = db.Database.GetDbConnection().CreateCommand();
        seed.CommandText = await File.ReadAllTextAsync(System.IO.Path.Combine(root!.FullName, "scripts/database/seeds/03b-reservation-policy-defaults.sql"));
        await seed.ExecuteNonQueryAsync();
        // Closed and stale candidates need active Operations attribution for pricing.
        db.StructureSiteStates.AddRange(
            new StructureSiteStateRow { SiteId = site, TenantId = tenant, Active = true },
            new StructureSiteStateRow { SiteId = ParkingSearchHttpTests.Near, TenantId = tenant, Active = true });
        db.AddRange(local, booking);
        await db.SaveChangesAsync();

        async Task<int?> Count(DateTimeOffset? start = null, DateTimeOffset? end = null)
        {
            var query = start.HasValue ? $"&startAt={Uri.EscapeDataString(start.Value.ToString("O"))}&endAt={Uri.EscapeDataString(end!.Value.ToString("O"))}" : "";
            var item = (await host.Data(Path + query)).GetProperty("items").EnumerateArray()
                .Single(i => i.GetProperty("siteId").GetGuid() == site);
            var count = item.GetProperty("availability").GetProperty("availableCount");
            return count.ValueKind == JsonValueKind.Null ? null : count.GetInt32();
        }
        Assert.Equal(57, await Count());
        booking.ExpectedStartTime = now.AddHours(3);
        booking.ExpectedEndTime = now.AddHours(5);
        await db.SaveChangesAsync();
        Assert.Equal(56, await Count());
        Assert.Equal(57, await Count(now.AddHours(1), now.AddHours(2)));
        Assert.Equal(57, await Count(now.AddHours(2), booking.ExpectedStartTime));
        Assert.Equal(56, await Count(now.AddHours(2), booking.ExpectedStartTime.AddMinutes(1)));
        var visit = new ParkingSessionRow { Id = Guid.NewGuid(), TenantId = tenant, SiteId = site,
            VehicleType = "CAR", SessionStatus = "ACTIVE", EntryTime = now, CurrentSlotId = slot, LocationScannedAt = now };
        // Facility still certifies structural eligibility when the Operations entry commits.
        db.Add(visit);
        await db.SaveChangesAsync();
        Assert.Equal(55, await Count());
        visit.RecordDeparture(DateTimeOffset.UtcNow, null);
        await db.SaveChangesAsync();
        // Operations releases the occupation after verified departure.
        Assert.Equal(56, await Count());
        booking.AcceptedOperationalPolicySnapshot = null;
        await db.SaveChangesAsync();
        // Only this reservation's named bay can be protected. The visit has departed,
        // leaving 56 other eligible bays and no independent admission or allocation deduction.
        foreach (var suffix in new[] { "", "&availableOnly=true" })
        {
            var items = (await host.Data(Path + suffix)).GetProperty("items");
            var far = items.EnumerateArray().Single(i => i.GetProperty("siteId").GetGuid() == site);
            var evaluatedAt = far.GetProperty("sourceAsOf").GetProperty("operations").GetDateTimeOffset();
            SearchTestHost.AssertAvailability(far, "current", null, 56, "lowerBound", evaluatedAt, null, evaluatedAt);
        }
        foreach (var (mode, expected) in new[] { ("partial", "unknown"), ("stale", "stale") })
        {
            await using var gated = await SearchTestHost.Start(capacityMode: mode, operationsConnection: connection);
            gated.Owners.ProtectionTenant = tenant;
            var items = (await gated.Data(Path)).GetProperty("items");
            var far = items.EnumerateArray().Single(i => i.GetProperty("siteId").GetGuid() == site);
            SearchTestHost.AssertAvailability(far, "current", null, null, "unknown", null, expected, null);
            Assert.Empty((await gated.Data(Path + "&availableOnly=true")).GetProperty("items").EnumerateArray());
        }
    }
}
