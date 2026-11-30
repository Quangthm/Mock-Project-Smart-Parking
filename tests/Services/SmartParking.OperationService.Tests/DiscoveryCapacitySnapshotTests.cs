using Microsoft.EntityFrameworkCore;
using SmartParking.OperationService.Application.Discovery;
using SmartParking.OperationService.Persistence.Repositories;
using SmartParking.OperationService.Domain.Entities;
using SmartParking.OperationService.Domain.Reservations;
using SmartParking.OperationService.Persistence;

namespace SmartParking.OperationService.Tests;

public sealed class DiscoveryCapacitySnapshotTests
{
    private static DiscoveryCapacityScope Scope(Guid tenant, Guid site, Guid[] slots, IReadOnlySet<Guid>? occupied = null) =>
        new(tenant, site, Guid.NewGuid(), DateTimeOffset.UtcNow,
            slots.Select(id => new NamedCapacityResource(id, ["CAR"], true, true)).ToArray(), occupied ?? new HashSet<Guid>(), true);

    private static async Task<ReservationDbContext> OpenAsync(Guid tenant, Guid site, DiscoveryBatchCommandObserver? observer = null)
    {
        var options = new DbContextOptionsBuilder<ReservationDbContext>().UseNpgsql(Environment.GetEnvironmentVariable("SMARTPARK_QUOTE_TEST_DB"));
        if (observer is not null) options.AddInterceptors(observer);
        var db = new ReservationDbContext(options.Options);
        await db.Database.OpenConnectionAsync();
        // Per-connection policies leave other disposable fixtures independent of this five-minute buffer.
        await db.Database.ExecuteSqlRawAsync("CREATE TEMP TABLE operational_policies (LIKE public.operational_policies INCLUDING ALL)");
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "SmartParking.slnx"))) dir = dir.Parent;
        await using var seed = db.Database.GetDbConnection().CreateCommand();
        seed.CommandText = await File.ReadAllTextAsync(Path.Combine(dir!.FullName, "scripts/database/seeds/03b-reservation-policy-defaults.sql"));
        await seed.ExecuteNonQueryAsync();
        await db.Database.ExecuteSqlRawAsync("UPDATE pg_temp.operational_policies SET inter_booking_buffer_minutes = 5");
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO pg_temp.operational_policies (tenant_id, site_id, arrival_late_tolerance_enabled) VALUES ({tenant}, {site}, false)");
        return db;
    }

    [QuoteDatabaseFact]
    public async Task FacilityPhysicalStateAndLocatedSessionMustAgreeForExactCount()
    {
        var tenant = Guid.NewGuid();
        var site = Guid.NewGuid();
        var slot = Guid.NewGuid();
        await using var db = await OpenAsync(tenant, site);
        var reader = new DiscoveryCapacityBatchReader(db);
        var occupied = new HashSet<Guid> { slot };
        var free = new HashSet<Guid>();
        async Task<int?> Count(IReadOnlySet<Guid> physical) =>
            (await reader.ReadAsync([Scope(tenant, site, [slot], physical)], "CAR", null, null, default))[0].Calculation?.GenerallyAvailableCount;
        Assert.Null(await Count(occupied));
        Assert.Equal(1, await Count(free));
        var now = DateTimeOffset.UtcNow;
        db.ParkingSessions.Add(new ParkingSessionRow { Id = Guid.NewGuid(), SiteId = site, TenantId = tenant,
            CurrentSlotId = slot, LocationScannedAt = now, EntryTime = now, CreatedAt = now, VehicleType = "CAR",
            Version = 1, SessionStatus = "ACTIVE" });
        await db.SaveChangesAsync();
        Assert.Null(await Count(free));
        Assert.Equal(0, await Count(occupied));
    }

    [QuoteDatabaseFact]
    public async Task ReaderUsesOneReadOnlySnapshotWhileAnotherWriterCommitsQuota()
    {
        var site = Guid.NewGuid();
        var tenant = Guid.NewGuid();
        var slot = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var window = new ReservationInterval(now.AddHours(1), now.AddHours(2));
        var inserted = false;
        await using var writer = new ReservationDbContext(new DbContextOptionsBuilder<ReservationDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable("SMARTPARK_QUOTE_TEST_DB")).Options);
        var observer = new DiscoveryBatchCommandObserver(async (command, ct) =>
        {
            if (inserted) return;
            writer.Add(new ReservationQuotaConfig { Id = Guid.NewGuid(), TenantId = tenant, SiteId = site,
                VehicleType = "CAR", IsActive = true, MaxReservationQuota = 0, CreatedAt = now, UpdatedAt = now });
            await writer.SaveChangesAsync(ct);
            inserted = true;
        });
        await using var readDb = await OpenAsync(tenant, site, observer);
        var reader = new DiscoveryCapacityBatchReader(readDb);
        var scope = Scope(tenant, site, [slot]);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var before = (await reader.ReadAsync([scope], "CAR", null, window, deadline.Token))[0];
        Assert.Equal(1, before.Calculation?.BookableCount);
        Assert.InRange(before.EvaluatedAt, now.AddSeconds(-1), DateTimeOffset.UtcNow.AddSeconds(1));
        Assert.Null(readDb.Database.CurrentTransaction);
        Assert.Empty(readDb.ChangeTracker.Entries());

        Assert.True(inserted);
        Assert.Equal(0, (await reader.ReadAsync([scope], "CAR", null, window, default))[0].Calculation?.BookableCount);
        Assert.Equal(1, (await reader.ReadAsync([scope], "CAR", null, null, default))[0].Calculation?.GenerallyAvailableCount);
        Assert.False(await writer.Reservations.AnyAsync(r => r.SiteId == site));
        Assert.False(await writer.ParkingSessions.AnyAsync(s => s.SiteId == site));
        Assert.False(await writer.SlotAllocations.AnyAsync(a => a.SiteId == site));
    }

    [QuoteDatabaseFact]
    public async Task IntervalLoadsClaimsInProspectiveBufferAndLeavesWriterReadsGuarded()
    {
        var site = Guid.NewGuid();
        var tenant = Guid.NewGuid();
        var slot = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var window = new ReservationInterval(now.AddHours(1), now.AddHours(2));
        await using var db = await OpenAsync(tenant, site);
        var reader = new DiscoveryCapacityBatchReader(db);
        var guarded = new ReservationAvailabilityRepository(db, new OperationsConcurrency(db));
        var row = new ReservationRow { Id = Guid.NewGuid(), SiteId = site, TenantId = tenant,
            VehicleType = "CAR", AccountId = Guid.NewGuid(), TargetSlotId = slot, Status = "CONFIRMED",
            AcceptedOperationalPolicySnapshot = """{"Values":{"RESERVATION_PROTECTION_WINDOW":0}}""",
            ExpectedStartTime = window.End.AddMinutes(4), ExpectedEndTime = window.End.AddHours(1), CreatedAt = now };
        db.Add(row);
        await db.SaveChangesAsync();
        var result = (await reader.ReadAsync([Scope(tenant, site, [slot, Guid.NewGuid()])], "CAR", null, window, default))[0];
        Assert.Equal(1, result.Calculation?.BookableCount);
        Assert.Equal(1, (await reader.ReadAsync([Scope(tenant, site, [slot])], "CAR", null, null, default))[0].Calculation?.GenerallyAvailableCount);
        await Assert.ThrowsAsync<InvalidOperationException>(() => guarded.ReadAsync(row, now, default));
        await Assert.ThrowsAsync<InvalidOperationException>(() => guarded.ReadPhysicalAsync(
            new ParkingSessionRow { SiteId = site, TenantId = tenant }, now, default));
    }
}
