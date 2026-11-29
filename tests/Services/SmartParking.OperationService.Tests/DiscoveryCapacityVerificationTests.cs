using System.Diagnostics;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SmartParking.OperationService.Application.Discovery;
using SmartParking.OperationService.Domain.Entities;
using SmartParking.OperationService.Domain.Reservations;
using SmartParking.OperationService.Persistence;
using SmartParking.OperationService.Persistence.Repositories;
using Xunit.Abstractions;

namespace SmartParking.OperationService.Tests;

public sealed class DiscoveryCapacityVerificationTests(ITestOutputHelper output)
{
    private static ReservationDbContext Context(DiscoveryBatchCommandObserver? observer = null)
    {
        var options = new DbContextOptionsBuilder<ReservationDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable("SMARTPARK_QUOTE_TEST_DB"));
        if (observer is not null) options.AddInterceptors(observer);
        return new(options.Options);
    }

    private static DiscoveryCapacityScope Scope() => new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
        DateTimeOffset.UtcNow, [new(Guid.NewGuid(), ["CAR"])], new HashSet<Guid>(), true);

    [QuoteDatabaseFact]
    public async Task PostgresBoundsEachFactFamilyBeforeMaterializationAndIsolatesOverflow()
    {
        await using var db = Context();
        var sessions = Scope();
        var bookings = Scope();
        var pins = Scope();
        var free = Scope();
        DiscoveryCapacityScope[] sites = [sessions, bookings, pins, free];
        var reader = new DiscoveryCapacityBatchReader(db);
        async Task Seed(int count)
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO parking_sessions(tenant_id, site_id, vehicle_type)
                SELECT {sessions.TenantId}, {sessions.SiteId}, 'CAR' FROM generate_series(1, {count})
                """);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO reservations(tenant_id,site_id,account_id,target_slot_id,vehicle_type,status,expected_start_time,expected_end_time)
                SELECT {bookings.TenantId}, {bookings.SiteId}, gen_random_uuid(), gen_random_uuid(), 'CAR','CONFIRMED',
                    now() - interval '1 hour', now() + interval '1 hour' FROM generate_series(1, {count})
                """);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO slot_allocations(tenant_id,site_id,slot_id,allocated_start_time,allocated_end_time,allocation_status)
                SELECT {pins.TenantId}, {pins.SiteId}, gen_random_uuid(), now() - interval '1 hour', now() + interval '1 hour',
                    'RESERVED' FROM generate_series(1, {count})
                """);
        }
        async Task Verify(int materialized, bool overflow)
        {
            var at = DateTimeOffset.UtcNow;
            var query = new DiscoveryFactBatchQuery(db, sites, at, sites.Select(_ => at).ToArray());
            Assert.Equal(materialized, (await query.Sessions().ToArrayAsync()).Length);
            Assert.Equal(materialized, (await query.Bookings([], at).ToArrayAsync()).Length);
            Assert.Equal(materialized, (await query.Allocations().ToArrayAsync()).Length);
            var result = await reader.ReadAsync(sites, "CAR", null, null, default);
            Assert.All(result.Take(3), r => Assert.Equal(overflow ? (int?)null : 1, r.Calculation?.GenerallyAvailableCount));
            Assert.Equal(1, result[3].Calculation?.GenerallyAvailableCount);
        }
        await Seed(2048);
        await Verify(2048, false);
        await Seed(7);
        await Verify(2049, true);
        Assert.Empty(db.ChangeTracker.Entries());
    }

    [QuoteDatabaseFact]
    public async Task PostgresHistoricalProtectionAndMissingEvidenceStayWithinOwnerScope()
    {
        await using var db = Context();
        // Standard platform seed is shared by the guarded and discovery fixtures.
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "SmartParking.slnx"))) root = root.Parent;
        var seed = Path.Combine(root!.FullName, "scripts/database/seeds/03b-reservation-policy-defaults.sql");
        await db.Database.OpenConnectionAsync();
        await using (var command = db.Database.GetDbConnection().CreateCommand())
        {
            command.CommandText = await File.ReadAllTextAsync(seed);
            await command.ExecuteNonQueryAsync();
        }
        var current = await db.Set<OperationalPolicyRow>().AsNoTracking().SingleAsync(r => r.IsActive && r.SiteId == null);
        var instant = DateTimeOffset.UtcNow;
        var now = instant.AddTicks(-(instant.UtcTicks % 10));
        var accepted = now.AddDays(-2);
        var a = Scope();
        var b = Scope();
        var c = Scope();
        var bad = Scope();
        var held = Scope();
        var before = accepted.AddDays(-1);
        var after = accepted.AddHours(1);
        // A superseded revision can still prove an earlier acceptance. Use a distinct historical version per run.
        current.Id = Guid.NewGuid();
        current.Version = Random.Shared.Next(10000, int.MaxValue);
        current.CreatedAt = current.EffectiveFrom = before;
        current.UpdatedAt = after;
        current.EffectiveUntil = after;
        current.IsActive = false;
        current.ReservationProtectionWindowHours = 6;
        current.OverrideBounds = """{"RESERVATION_PROTECTION_WINDOW":{"minimum":0,"maximum":360}}""";
        db.Add(current);
        OperationalPolicyRow Site(DiscoveryCapacityScope scope, int version, bool active, int? hours) => new()
        {
            Id = Guid.NewGuid(), Version = version, TenantId = scope.TenantId, SiteId = scope.SiteId, IsActive = active,
            CreatedAt = before, EffectiveFrom = active ? after : before, UpdatedAt = after,
            EffectiveUntil = active ? null : after, ReservationProtectionWindowHours = hours, ArrivalLateToleranceEnabled = false
        };
        var oldA = Site(a, 1, false, 6);
        var oldB = Site(b, 1, false, 0);
        db.AddRange(oldA, oldB, Site(a, 2, true, null), Site(b, 2, true, null));
        db.Add(new StructureEditHoldRow { SiteId = held.SiteId, TenantId = held.TenantId, Token = Guid.NewGuid(), CreatedAt = now });
        var start = now.AddHours(8);
        ReservationRow Row(DiscoveryCapacityScope scope, string? json) => new()
        {
            Id = Guid.NewGuid(), TenantId = scope.TenantId, SiteId = scope.SiteId, TargetSlotId = scope.Resources.Single().SlotId,
            AccountId = Guid.NewGuid(), VehicleType = "CAR", Status = "CONFIRMED", CreatedAt = accepted,
            ExpectedStartTime = start, ExpectedEndTime = start.AddHours(1), AcceptedOperationalPolicySnapshot = json
        };
        string References(OperationalPolicyRow s) => JsonSerializer.Serialize(new { Platform = new { current.Id, current.Version },
            Site = new { s.Id, s.Version }, Values = new { RESERVATION_PROTECTION_WINDOW = "unreadable" } });
        db.AddRange(Row(a, References(oldA)), Row(b, References(oldB)), Row(c, null), Row(bad, References(oldA)));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var reader = new DiscoveryCapacityBatchReader(db);
        var point = start.AddHours(-6);
        var early = await reader.ReadAsync([a], "CAR", point.AddSeconds(-1), null, default);
        Assert.Equal(1, early[0].Calculation?.GenerallyAvailableCount);
        var result = await reader.ReadAsync([a,b,c,bad,held], "CAR", point, null, default);
        Assert.Equal(0, result[0].Calculation?.GenerallyAvailableCount);
        Assert.Equal(1, result[1].Calculation?.GenerallyAvailableCount);
        Assert.All(result.Skip(2), r => Assert.Null(r.Calculation?.GenerallyAvailableCount));
        Assert.Empty(db.ChangeTracker.Entries());
    }

    [QuoteDatabaseFact]
    public async Task PostgresCurrentBatchCommandCountsAcrossRepresentativeSizes()
    {
        foreach (var size in new[] { 1, 10, 100 })
        {
            var observer = new DiscoveryBatchCommandObserver((_, _) => Task.CompletedTask);
            await using var db = Context(observer);
            var scopes = Enumerable.Range(0, size).Select(_ => Scope()).ToArray();
            var watch = Stopwatch.StartNew();
            var result = await new DiscoveryCapacityBatchReader(db).ReadAsync(scopes, "CAR", null, null, default);
            watch.Stop();
            Assert.All(result, r => Assert.Equal(1, r.Calculation?.GenerallyAvailableCount));
            Assert.Equal(6, observer.Selects);
            output.WriteLine($"{size} site(s), {observer.Selects} SELECTs, zero main fact rows, total {watch.Elapsed.TotalMilliseconds:F1} ms");
        }
    }
}
