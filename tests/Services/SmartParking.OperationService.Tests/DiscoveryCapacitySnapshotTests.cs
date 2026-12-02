using Microsoft.EntityFrameworkCore;
using SmartParking.OperationService.Application.Discovery;
using SmartParking.OperationService.Persistence.Repositories;
using SmartParking.OperationService.Domain.Entities;
using SmartParking.OperationService.Domain.Reservations;
using SmartParking.OperationService.Persistence;

namespace SmartParking.OperationService.Tests;

public sealed class DiscoveryCapacitySnapshotTests
{
    private static DiscoveryCapacityScope Scope(Guid tenant, Guid site, Guid[] slots) =>
        new(tenant, site, Guid.NewGuid(), DateTimeOffset.UtcNow,
            slots.Select(id => new NamedCapacityResource(id, ["CAR"], true, true)).ToArray(), true, true);

    [Fact]
    public async Task ScanReaderRequiresTheWriterGuardsBeforeOpeningAnIndependentRead()
    {
        using var db = new ReservationDbContext(new DbContextOptionsBuilder<ReservationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var reader = new DiscoveryCapacityBatchReader(db, new OperationsConcurrency(db));
        await Assert.ThrowsAsync<InvalidOperationException>(() => reader.ReadCurrentForGuardedScanAsync(
            Scope(Guid.NewGuid(), Guid.NewGuid(), []), "29A12345", default));
    }

    [QuoteDatabaseFact]
    public async Task PersistedPolicyRecoveryRequiresAcceptanceTimeAndAnAuthorizedOverride()
    {
        var tenant = Guid.NewGuid();
        var site = Guid.NewGuid();
        var slot = Guid.NewGuid();
        await using var db = await OpenAsync(tenant, site);
        var platform = await db.Set<OperationalPolicyRow>().SingleAsync(p => p.TenantId == null);
        var local = await db.Set<OperationalPolicyRow>().SingleAsync(p => p.SiteId == site);
        var now = DateTimeOffset.UtcNow;
        var acceptedAt = now.AddHours(-1);
        platform.EffectiveFrom = platform.CreatedAt = now.AddDays(-2);
        local.EffectiveFrom = local.CreatedAt = now.AddDays(-1);
        local.InterBookingBufferMinutes = 17; // Platform seed grants no override for this key.
        var row = new ReservationRow { Id = Guid.NewGuid(), AccountId = Guid.NewGuid(), SiteId = site,
            TenantId = tenant, TargetSlotId = slot, VehicleType = "CAR", Status = "CONFIRMED", CreatedAt = acceptedAt,
            ExpectedStartTime = now.AddHours(3), ExpectedEndTime = now.AddHours(4),
            AcceptedOperationalPolicySnapshot = System.Text.Json.JsonSerializer.Serialize(new {
                Platform = new { platform.Id, platform.Version }, Site = new { local.Id, local.Version } }) };
        db.Add(row);
        await db.SaveChangesAsync();
        var reader = new DiscoveryCapacityBatchReader(db);
        var scope = Scope(tenant, site, [slot]);
        var stay = new ReservationInterval(now.AddMinutes(20), now.AddMinutes(50));
        async Task<AvailabilityCalculation> Read(ReservationInterval? interval) =>
            Assert.IsType<AvailabilityCalculation>((await reader.ReadAsync([scope], "CAR", null, interval, default)).Single().Calculation);
        Assert.Equal(0, (await Read(null)).G.Exact);
        Assert.Equal(AvailabilityMeasure.Unknown, (await Read(stay)).B);
        // With an admissible buffer, only the persisted advance-booking horizon changes this result.
        local.InterBookingBufferMinutes = null;
        platform.MaxAdvanceBookingDays = 1;
        var distant = new ReservationInterval(now.AddHours(36), now.AddHours(37));
        await db.SaveChangesAsync();
        Assert.Equal(0, (await Read(distant)).B.Exact);
        platform.MaxAdvanceBookingDays = 2;
        await db.SaveChangesAsync();
        Assert.Equal(1, (await Read(distant)).B.Exact);
        var oldVersion = local.Version;
        local.Version++;
        await db.SaveChangesAsync();
        Assert.Null((await Read(null)).Resources.Single().AdvanceProtection);
        local.Version = oldVersion;
        local.EffectiveFrom = acceptedAt.AddMinutes(1);
        await db.SaveChangesAsync();
        var tooLate = await Read(null);
        Assert.Null(tooLate.Resources.Single().AdvanceProtection);
        Assert.Null(tooLate.G.Exact);
        Assert.Equal(0, (await Read(new(row.ExpectedStartTime, row.ExpectedEndTime))).B.Exact);
    }

    private static async Task<ReservationDbContext> OpenAsync(Guid tenant, Guid site, DiscoveryBatchCommandObserver? observer = null)
    {
        var options = new DbContextOptionsBuilder<ReservationDbContext>().UseNpgsql(Environment.GetEnvironmentVariable("SMARTPARK_QUOTE_TEST_DB"));
        if (observer is not null) options.AddInterceptors(observer);
        var db = new ReservationDbContext(options.Options);
        await db.Database.OpenConnectionAsync();
        // Per-connection policies leave other disposable fixtures independent of this configured buffer.
        await db.Database.ExecuteSqlRawAsync("CREATE TEMP TABLE operational_policies (LIKE public.operational_policies INCLUDING ALL)");
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "SmartParking.slnx"))) dir = dir.Parent;
        await using var seed = db.Database.GetDbConnection().CreateCommand();
        seed.CommandText = await File.ReadAllTextAsync(Path.Combine(dir!.FullName, "scripts/database/seeds/03b-reservation-policy-defaults.sql"));
        await seed.ExecuteNonQueryAsync();
        await db.Database.ExecuteSqlRawAsync("UPDATE pg_temp.operational_policies SET inter_booking_buffer_minutes = 15");
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO pg_temp.operational_policies (tenant_id, site_id, arrival_late_tolerance_enabled) VALUES ({tenant}, {site}, false)");
        return db;
    }

    [QuoteDatabaseFact]
    public async Task RecordedOccupationAndDepartureDetermineCurrentCount()
    {
        var tenant = Guid.NewGuid();
        var site = Guid.NewGuid();
        var slot = Guid.NewGuid();
        await using var db = await OpenAsync(tenant, site);
        var reader = new DiscoveryCapacityBatchReader(db);
        async Task<int?> Count() =>
            (await reader.ReadAsync([Scope(tenant, site, [slot])], "CAR", null, null, default))[0].Calculation?.GenerallyAvailableCount;
        Assert.Equal(1, await Count());
        var now = DateTimeOffset.UtcNow;
        var visit = new ParkingSessionRow { Id = Guid.NewGuid(), SiteId = site, TenantId = tenant,
            CurrentSlotId = slot, LocationScannedAt = now.AddHours(-4), EntryTime = now.AddHours(-5),
            CreatedAt = now.AddHours(-5), VehicleType = "CAR",
            Version = 1, SessionStatus = "ACTIVE" };
        db.Add(visit);
        await db.SaveChangesAsync();
        Assert.Equal(0, await Count());
        var point = now.AddMinutes(90);
        async Task<int?> Future() => (await reader.ReadAsync([Scope(tenant, site, [slot])],
            "CAR", point, null, default))[0].Calculation?.GenerallyAvailableCount;
        await db.Database.ExecuteSqlRawAsync("UPDATE pg_temp.operational_policies SET occupancy_validity_timespan_hours = 1 WHERE site_id IS NULL");
        Assert.Equal(1, await Future());
        var previous = Assert.Single(await reader.ReadAsync([Scope(tenant, site, [slot])], "CAR", point, null, default));
        point = previous.EvaluatedAt.AddHours(1);
        // The next DB evaluation rolls past the previous cutoff without a new scan.
        var rolled = Assert.Single(await reader.ReadAsync([Scope(tenant, site, [slot])], "CAR", point, null, default));
        Assert.True(rolled.EvaluatedAt > previous.EvaluatedAt);
        Assert.Equal(0, rolled.Calculation!.G.Exact);
        point = now.AddMinutes(90);
        await db.Database.ExecuteSqlRawAsync("UPDATE pg_temp.operational_policies SET occupancy_validity_timespan_hours = 2 WHERE site_id IS NULL");
        Assert.Equal(0, await Future());
        visit.RecordDeparture(DateTimeOffset.UtcNow, null);
        await db.SaveChangesAsync();
        Assert.Equal(1, await Count());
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
            ExpectedStartTime = window.End.AddMinutes(14), ExpectedEndTime = window.End.AddHours(1), CreatedAt = now };
        db.Add(row);
        await db.SaveChangesAsync();
        var result = (await reader.ReadAsync([Scope(tenant, site, [slot, Guid.NewGuid()])], "CAR", null, window, default))[0];
        Assert.Equal(1, result.Calculation?.BookableCount);
        Assert.Equal(1, (await reader.ReadAsync([Scope(tenant, site, [slot])], "CAR", null, null, default))[0].Calculation?.GenerallyAvailableCount);
        await db.Database.ExecuteSqlRawAsync("UPDATE pg_temp.operational_policies SET inter_booking_buffer_minutes = 0 WHERE tenant_id IS NULL");
        async Task<int?> Bookable() => (await reader.ReadAsync([Scope(tenant, site, [slot, Guid.NewGuid()])],
            "CAR", null, window, default))[0].Calculation?.BookableCount;
        Assert.Equal(2, await Bookable());
        var quota = new ReservationQuotaConfig { Id = Guid.NewGuid(), TenantId = tenant, SiteId = site, VehicleType = "CAR",
            IsActive = false, MaxReservationQuota = 0, CreatedAt = now, UpdatedAt = now };
        db.Add(quota);
        await db.SaveChangesAsync();
        Assert.Equal(2, await Bookable());
        quota.IsActive = true;
        await db.SaveChangesAsync();
        Assert.Equal(0, await Bookable());
        quota.MaxReservationQuota = 2;
        row.ExpectedStartTime = window.Start;
        row.TargetSlotId = Guid.NewGuid();
        await db.SaveChangesAsync();
        Assert.Equal(1, await Bookable());
        row.TargetSlotId = slot;
        row.Status = "PENDING_PAYMENT";
        row.CreatedAt = now.AddMinutes(-10);
        row.HoldExpiresAt = now.AddMinutes(20);
        await db.SaveChangesAsync();
        await db.Database.ExecuteSqlRawAsync("UPDATE pg_temp.operational_policies SET payment_hold_duration_minutes = 1 WHERE site_id IS NULL");
        Assert.Equal(1, await Bookable());
        row.HoldExpiresAt = now.AddMinutes(-1);
        await db.SaveChangesAsync();
        Assert.Equal(2, await Bookable());
        await db.Database.ExecuteSqlRawAsync("UPDATE pg_temp.operational_policies SET is_active = false WHERE site_id IS NOT NULL");
        var incomplete = Assert.Single(await reader.ReadAsync([Scope(tenant, site, [slot])], "CAR", null, window, default));
        Assert.Equal(1, incomplete.Calculation!.G.Exact);
        Assert.Equal(AvailabilityMeasure.Unknown, incomplete.Calculation.B);
        quota.MaxReservationQuota = 0;
        await db.SaveChangesAsync();
        Assert.Equal(0, await Bookable());
        await Assert.ThrowsAsync<InvalidOperationException>(() => guarded.ReadAsync(row, now, default));
    }
}
