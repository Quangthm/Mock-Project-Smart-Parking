using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SmartParking.OperationService.Domain.Entities;
using SmartParking.OperationService.Domain.Reservations;
using SmartParking.OperationService.Persistence;
using SmartParking.OperationService.Tests;

namespace SmartParking.UserService.Tests;

public sealed class ParkingSearchProtectionTests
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

    [Fact]
    public async Task OnlyExactCountsReachFiltersAndAvailabilityCursors()
    {
        await using var host = await SearchTestHost.Start(capacityMode: "known");
        var source = host.CapacitySource!;
        var path = Path + "&sort=availability&limit=1";
        foreach (var suffix in new[] { "", "&startAt=2031-01-01T01:00:00Z&endAt=2031-01-01T02:00:00Z" })
        {
            foreach (var measure in new[] { AvailabilityMeasure.AtLeast(2), AvailabilityMeasure.Unknown })
            {
                source.MeasureOverride = measure;
                var items = (await host.Data(Path + "&sort=availability" + suffix)).GetProperty("items");
                Assert.Equal(ParkingSearchHttpTests.Near, items[0].GetProperty("siteId").GetGuid());
                Assert.Equal(0, items[0].GetProperty("availability").GetProperty("availableCount").GetInt32());
                Assert.Equal(ParkingSearchHttpTests.Far, items[1].GetProperty("siteId").GetGuid());
                Assert.Equal(JsonValueKind.Null, items[1].GetProperty("availability").GetProperty("availableCount").ValueKind);
                Assert.Empty((await host.Data(path + suffix + "&availableOnly=true")).GetProperty("items").EnumerateArray());
            }
            var cursor = (await host.Data(path + suffix)).GetProperty("nextCursor").GetString()!;
            source.MeasureOverride = AvailabilityMeasure.Known(2);
            var available = await host.Data(path + suffix + "&availableOnly=true");
            Assert.Equal(2, available.GetProperty("items")[0].GetProperty("availability").GetProperty("availableCount").GetInt32());
            await host.Error(path + suffix + "&cursor=" + Uri.EscapeDataString(cursor), 409);
        }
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
        // Facility still reports AVAILABLE when the Operations entry commits.
        db.Add(visit);
        await db.SaveChangesAsync();
        Assert.Equal(55, await Count());
        host.Owners.OccupiedSlot = slot;
        visit.RecordDeparture(DateTimeOffset.UtcNow, null);
        await db.SaveChangesAsync();
        // The replica still reports OCCUPIED after verified departure.
        Assert.Equal(56, await Count());
        host.Owners.OccupiedSlot = null;
        booking.AcceptedOperationalPolicySnapshot = null;
        await db.SaveChangesAsync();
        Assert.Null(await Count());
        Assert.Empty((await host.Data(Path + "&availableOnly=true")).GetProperty("items").EnumerateArray());
        foreach (var (mode, expected) in new[] { ("partial", "unknown"), ("stale", "stale") })
        {
            await using var gated = await SearchTestHost.Start(capacityMode: mode, operationsConnection: connection);
            var items = (await gated.Data(Path)).GetProperty("items");
            var far = items.EnumerateArray().Single(i => i.GetProperty("siteId").GetGuid() == site);
            Assert.Equal(JsonValueKind.Null, far.GetProperty("availability").GetProperty("availableCount").ValueKind);
            Assert.Equal(expected, far.GetProperty("fieldStatus").GetProperty("availability").GetProperty("freshness").GetString());
        }
    }
}
