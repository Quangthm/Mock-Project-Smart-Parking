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
        DateTimeOffset.UtcNow, [new(Guid.NewGuid(), ["CAR"], true, true)], new HashSet<Guid>(), true);

    [QuoteDatabaseFact]
    public async Task PostgresAv21LinkedAdmissions()
    {
        await using var db = Context();
        var reader = new DiscoveryCapacityBatchReader(db);
        var scope = Scope() with { Resources = Enumerable.Range(0, 5)
            .Select(_ => new NamedCapacityResource(Guid.NewGuid(), ["CAR"], true, true)).ToArray() };
        var slot = scope.Resources.First().SlotId;
        var now = DateTimeOffset.UtcNow;
        var empty = new HashSet<Guid>();
        var occupied = new HashSet<Guid> { slot };
        ParkingSessionRow Admit(string category = "CAR", Guid? owner = null) => new()
        {
            Id = Guid.NewGuid(), TenantId = scope.TenantId, SiteId = scope.SiteId, ReservationId = owner,
            VehicleType = category, SessionStatus = "ACTIVE", EntryTime = now.AddMinutes(-1), CreatedAt = now
        };
        ReservationRow Book(DiscoveryCapacityScope ownerScope, int hoursAhead) => new()
        {
            Id = Guid.NewGuid(), TenantId = ownerScope.TenantId, SiteId = ownerScope.SiteId, AccountId = Guid.NewGuid(),
            TargetSlotId = slot, ActiveClaimSlotId = slot, VehicleType = "CAR", Status = "CONFIRMED", CreatedAt = now,
            ExpectedStartTime = now.AddHours(hoursAhead), ExpectedEndTime = now.AddHours(hoursAhead + 1),
            AcceptedOperationalPolicySnapshot = """{"Values":{"RESERVATION_PROTECTION_WINDOW":240}}"""
        };
        async Task Check(int? general, int? signed)
        {
            await db.SaveChangesAsync();
            var result = Assert.Single(await reader.ReadAsync([scope], "CAR", null, null, default));
            Assert.NotNull(result.Calculation);
            Assert.Equal(general, result.Calculation.GenerallyAvailableCount);
            Assert.Equal(signed, result.Calculation.WalkInAdmissibleCount);
            Assert.NotNull(scope.PhysicallyOccupied);
            Assert.Equal(scope.PhysicallyOccupied.Contains(slot),
                result.Calculation.Resources.Single(r => r.SlotId == slot).ActuallyOccupied);
        }
        await Check(5, 5);
        var bike = Admit("MOTORCYCLE");
        db.Add(bike);
        await Check(5, 5);
        var car = Admit();
        db.Add(car);
        await Check(5, 4);
        var excluded = Guid.NewGuid();
        scope = scope with { ExcludedWithPossibleOccupants = new HashSet<Guid> { excluded } };
        await Check(5, null);
        bike.RecordSlotScan(excluded, now);
        await Check(5, 4);
        car.RecordSlotScan(slot, now);
        scope = scope with { PhysicallyOccupied = occupied };
        await Check(4, 4);
        var booking = Book(scope, 2);
        db.Add(booking);
        await Check(4, 3);
        var arrivals = Enumerable.Range(0, 3).Select(_ => Admit()).ToList();
        db.AddRange(arrivals);
        await Check(4, 0);
        var fourth = Admit();
        db.Add(fourth);
        await Check(4, -1);
        foreach (var arrival in arrivals.Append(fourth).Append(car)) arrival.RecordDeparture(now, null);
        scope = scope with { PhysicallyOccupied = empty };
        await Check(4, 4);

        var linked = Admit(owner: booking.Id);
        db.Add(linked);
        await Check(4, 4);
        // A still-confirmed owner beyond lookahead can explain an admission without blocking its future bay now.
        booking.ExpectedStartTime = now.AddHours(8);
        booking.ExpectedEndTime = now.AddHours(9);
        await Check(5, 4);
        var point = DateTimeOffset.UtcNow;
        var query = new DiscoveryFactBatchQuery(db, [scope], point, [point]);
        var key = (scope.TenantId, scope.SiteId, booking.Id);
        var admittedOwners = new HashSet<(Guid, Guid, Guid)> { key };
        Assert.Empty(await query.Bookings([], point).ToListAsync());
        Assert.Equal(booking.Id, (await query.Bookings([key], point, admittedOwners).SingleAsync()).Id);

        // Only the accepted site revision inherited the platform duration at acceptance.
        var platform = await db.Set<OperationalPolicyRow>().AsNoTracking().SingleAsync(p => p.IsActive && p.SiteId == null);
        var historical = new OperationalPolicyRow { Id = Guid.NewGuid(), TenantId = scope.TenantId,
            SiteId = scope.SiteId, Version = 1, IsActive = false, ArrivalLateToleranceEnabled = false,
            CreatedAt = now.AddDays(-1), EffectiveFrom = now.AddDays(-1), UpdatedAt = now.AddTicks(10),
            EffectiveUntil = now.AddTicks(10) };
        db.Add(historical);
        string References(int version) => JsonSerializer.Serialize(new { Platform = new { platform.Id, platform.Version },
            Site = new { historical.Id, Version = version } });
        booking.ExpectedStartTime = now.AddHours(2);
        booking.ExpectedEndTime = now.AddHours(3);
        booking.AcceptedOperationalPolicySnapshot = References(1);
        await Check(4, 4);
        booking.AcceptedOperationalPolicySnapshot = References(2);
        await Check(null, null);

        booking.Status = "CANCELLED";
        booking.ActiveClaimSlotId = null;
        await Check(5, 4);
        Assert.Empty(await query.Bookings([], point).ToListAsync());
        Assert.Equal("CANCELLED", (await query.Bookings([key], point, admittedOwners).SingleAsync()).Status);
        // The FK admits only real owners. A foreign owner is unresolvable for this site even when it exists.
        foreach (var foreignScope in new[] { scope with { TenantId = Guid.NewGuid() }, scope with { SiteId = Guid.NewGuid() } })
        {
            var foreign = Book(foreignScope, 8);
            db.Add(foreign);
            await db.SaveChangesAsync();
            linked.ReservationId = foreign.Id;
            await Check(5, null);
        }
        linked.RecordDeparture(now, null);
        await Check(5, 5);
    }

    [QuoteDatabaseFact]
    public async Task PostgresAv21LinkedOwnerOverflow()
    {
        await using var db = Context();
        var full = Scope();
        var free = Scope();
        var slot = full.Resources.Single().SlotId;
        var reader = new DiscoveryCapacityBatchReader(db);
        var window = """{"Values":{"RESERVATION_PROTECTION_WINDOW":240}}""";
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO reservations(tenant_id,site_id,account_id,target_slot_id,vehicle_type,status,
                expected_start_time,expected_end_time,accepted_operational_policy_snapshot)
            SELECT {full.TenantId},{full.SiteId},gen_random_uuid(),{slot},'CAR','CONFIRMED',
                now() + interval '1 hour' + i * interval '1 second',
                now() + interval '1 hour' + (i + 1) * interval '1 second',CAST({window} AS jsonb)
            FROM generate_series(1,2048) i
            """);
        var owner = new ReservationRow { Id = Guid.NewGuid(), TenantId = full.TenantId, SiteId = full.SiteId,
            AccountId = Guid.NewGuid(), TargetSlotId = slot, Status = "CANCELLED", VehicleType = "CAR",
            ExpectedStartTime = DateTimeOffset.UtcNow.AddDays(-2), ExpectedEndTime = DateTimeOffset.UtcNow.AddDays(-1),
            CreatedAt = DateTimeOffset.UtcNow.AddDays(-3) };
        db.Add(owner);
        await db.SaveChangesAsync();
        async Task Check(bool overflow)
        {
            var results = await reader.ReadAsync([full, free], "CAR", null, null, default);
            Assert.Equal(full.SiteId, results[0].SiteId);
            if (overflow) Assert.Null(results[0].Calculation);
            else
            {
                Assert.Equal(0, results[0].Calculation?.GenerallyAvailableCount);
                Assert.Equal(0, results[0].Calculation?.WalkInAdmissibleCount);
            }
            Assert.Equal(free.SiteId, results[1].SiteId);
            Assert.Equal(1, results[1].Calculation?.GenerallyAvailableCount);
            Assert.Equal(1, results[1].Calculation?.WalkInAdmissibleCount);
        }
        await Check(false);
        db.Add(new ParkingSessionRow { Id = Guid.NewGuid(), TenantId = full.TenantId, SiteId = full.SiteId,
            ReservationId = owner.Id, VehicleType = "CAR", SessionStatus = "ACTIVE",
            EntryTime = DateTimeOffset.UtcNow.AddMinutes(-1) });
        await db.SaveChangesAsync();
        var at = DateTimeOffset.UtcNow;
        var query = new DiscoveryFactBatchQuery(db, [full], at, [at]);
        var key = (full.TenantId, full.SiteId, owner.Id);
        Assert.Equal(2048, await query.Bookings([], at).CountAsync());
        var withOwner = await query.Bookings([key], at, new HashSet<(Guid, Guid, Guid)> { key }).ToListAsync();
        Assert.Equal(2049, withOwner.Count);
        Assert.Contains(withOwner, b => b.Id == owner.Id);
        await Check(true);
    }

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
