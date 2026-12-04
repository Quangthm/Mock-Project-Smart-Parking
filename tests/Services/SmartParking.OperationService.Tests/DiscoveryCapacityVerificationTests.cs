using System.Diagnostics;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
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

    [QuoteDatabaseFact]
    public async Task PostgresKeepsOffStockLocationsAndRejectsInvalidQuota()
    {
        await using var db = Context();
        var scope = Scope();
        var ordinary = scope.Resources.Single();
        var backup = ordinary with { SlotId = Guid.NewGuid(), FixedBackup = true };
        var restricted = ordinary with { SlotId = Guid.NewGuid(), EligibleAtPoint = false, EligibleThroughoutRequestedStay = false };
        var retired = Guid.NewGuid();
        scope = scope with { Resources = [ordinary, backup, restricted] };
        var now = DateTimeOffset.UtcNow;
        foreach (var slot in new Guid?[] { backup.SlotId, restricted.SlotId, retired, null })
            db.Add(new ParkingSessionRow { Id = Guid.NewGuid(), TenantId = scope.TenantId, SiteId = scope.SiteId,
                CurrentSlotId = slot, EntryTime = now.AddMinutes(-5), VehicleType = "CAR", SessionStatus = "ACTIVE" });
        await db.SaveChangesAsync();
        var query = new DiscoveryFactBatchQuery(db, [scope], now, [now]);
        var sessions = await query.Sessions().ToArrayAsync();
        Assert.Equal(4, sessions.Length);
        Assert.Contains(sessions, v => v.CurrentSlotId == retired);
        var reader = new DiscoveryCapacityBatchReader(db);
        async Task<AvailabilityCalculation?> Read() =>
            (await reader.ReadAsync([scope], "CAR", null, null, default)).Single().Calculation;
        var calculation = Assert.IsType<AvailabilityCalculation>(await Read());
        Assert.Equal(1, calculation.G.Exact);
        Assert.Equal(0, calculation.W.Exact);
        Assert.All(calculation.Resources.Where(r => r.SlotId != ordinary.SlotId), r => Assert.True(r.ActuallyOccupied));
        Assert.DoesNotContain(calculation.Resources, r => r.SlotId == retired);

        var invalid = await Assert.ThrowsAsync<Npgsql.PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO reservation_quota_configs (tenant_id, site_id, vehicle_type, max_reservation_quota)
            VALUES ({scope.TenantId}, {scope.SiteId}, 'CAR', -1)
            """));
        Assert.Equal("23514", invalid.SqlState);
        db.StructureSiteStates.Add(new() { SiteId = scope.SiteId, TenantId = scope.TenantId, Active = false });
        await db.SaveChangesAsync();
        var inactive = Assert.IsType<AvailabilityCalculation>(await Read());
        Assert.Equal(0, inactive.G.Exact);
        Assert.True(inactive.Resources.Single(r => r.SlotId == backup.SlotId).ActuallyOccupied);
    }

    [QuoteDatabaseFact]
    public async Task PostgresCancelsBlockedFactReadAndReleasesSnapshot()
    {
        await using var blocker = Context();
        await using var held = await blocker.Database.BeginTransactionAsync();
        await blocker.Database.ExecuteSqlRawAsync("LOCK TABLE slot_allocations IN ACCESS EXCLUSIVE MODE");
        await using var db = Context();
        await db.Database.OpenConnectionAsync();
        var pid = ((Npgsql.NpgsqlConnection)db.Database.GetDbConnection()).ProcessID;
        var reader = new DiscoveryCapacityBatchReader(db);
        var scope = Scope();
        using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var pending = reader.ReadAsync([scope], "CAR", null, null, budget.Token);
        try
        {
            while (!await blocker.Database.SqlQuery<bool>($"""SELECT cardinality(pg_blocking_pids({pid})) > 0 AS "Value" """)
                       .SingleAsync(budget.Token))
                await Task.Delay(10, budget.Token);
            var watch = Stopwatch.StartNew();
            await budget.CancelAsync();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
            output.WriteLine($"CANCEL verified DB lock wait; cancellation to reader unwind {watch.Elapsed.TotalMilliseconds:F1} ms");
        }
        finally
        {
            await held.RollbackAsync();
            await budget.CancelAsync();
            try { await pending; } catch (OperationCanceledException) { }
        }
        Assert.Null(db.Database.CurrentTransaction);
        Assert.Equal(1, (await reader.ReadAsync([scope], "CAR", null, null, default)).Single().Calculation!.W.Exact);
    }

    [QuoteDatabaseFact]
    public async Task PostgresMeasuresSparseAndPopulatedReaderAcrossBatchSizes()
    {
        await using var seed = Context();
        var now = DateTimeOffset.UtcNow;
        var platform = await seed.Set<OperationalPolicyRow>().SingleAsync(p => p.IsActive && p.SiteId == null);
        var sites = Enumerable.Range(0, 100).Select(_ => Scope() with {
            Resources = Enumerable.Range(0, 8).Select(_ => new NamedCapacityResource(Guid.NewGuid(), ["CAR"], true, true)).ToArray()
        }).ToArray();
        var pins = new List<SlotAllocationRow>();
        foreach (var site in sites)
        {
            var policy = new OperationalPolicyRow { Id = Guid.NewGuid(), TenantId = site.TenantId, SiteId = site.SiteId,
                Version = 1, CreatedAt = now.AddHours(-1), EffectiveFrom = now.AddHours(-1), UpdatedAt = now,
                IsActive = true, ArrivalLateToleranceEnabled = false };
            seed.Add(policy);
        }
        await seed.SaveChangesAsync();
        foreach (var size in new[] { 1, 10, 100 })
            await Measure(sites[..size], now, populated: false);

        var policies = seed.Set<OperationalPolicyRow>().Local.ToDictionary(p => p.Id);
        var sitePolicies = policies.Values.Where(p => p.SiteId.HasValue).ToDictionary(p => p.SiteId!.Value);
        foreach (var site in sites)
        {
            var slots = site.Resources.ToArray();
            var policy = sitePolicies[site.SiteId];
            var refs = JsonSerializer.Serialize(new { Platform = new { platform.Id, platform.Version },
                Site = new { policy.Id, policy.Version } });
            for (var index = 0; index < 4; index++)
            {
                var owner = new ReservationRow { Id = Guid.NewGuid(), AccountId = Guid.NewGuid(), TenantId = site.TenantId,
                    SiteId = site.SiteId, VehicleType = "CAR", Status = "CONFIRMED", TargetSlotId = slots[index].SlotId,
                    CreatedAt = now, ExpectedStartTime = now.AddHours(-1),
                    ExpectedEndTime = index < 2 ? now.AddMinutes(-5) : now.AddHours(3), AcceptedOperationalPolicySnapshot = refs };
                seed.Add(owner);
                if (index < 2)
                    pins.Add(new SlotAllocationRow { Id = Guid.NewGuid(), TenantId = site.TenantId, SiteId = site.SiteId,
                        SlotId = slots[index].SlotId, ReservationId = owner.Id, AllocationStatus = "RESERVED",
                        AllocatedStartTime = now.AddHours(-1), AllocatedEndTime = now.AddHours(3), CreatedAt = now });
            }
            foreach (var bay in slots.Skip(6))
                seed.Add(new ParkingSessionRow { Id = Guid.NewGuid(), TenantId = site.TenantId, SiteId = site.SiteId,
                    VehicleType = "CAR", SessionStatus = "ACTIVE", CurrentSlotId = bay.SlotId, EntryTime = now.AddMinutes(-5) });
        }
        await seed.SaveChangesAsync();
        seed.AddRange(pins);
        await seed.SaveChangesAsync();
        await seed.Database.ExecuteSqlRawAsync("ANALYZE reservations, parking_sessions, slot_allocations");
        foreach (var size in new[] { 1, 10, 100 })
        {
            await Measure(sites[..size], now, populated: true);
            await ExplainOwners(seed, sites[..size], now);
        }
    }

    private async Task Measure(DiscoveryCapacityScope[] sites, DateTimeOffset now, bool populated)
    {
        foreach (var purpose in new[] { AvailabilityEvaluationPurpose.Current, AvailabilityEvaluationPurpose.FuturePoint,
                     AvailabilityEvaluationPurpose.Interval })
        {
            var watch = new Stopwatch();
            var committed = TimeSpan.Zero;
            int begins = 0, commits = 0, selects = 0, readOnly = 0, historyIds = 0;
            var options = new DbContextOptionsBuilder<ReservationDbContext>()
                .UseNpgsql(Environment.GetEnvironmentVariable("SMARTPARK_QUOTE_TEST_DB"))
                .LogTo((id, _) => id == RelationalEventId.CommandExecuted || id == RelationalEventId.TransactionStarted ||
                    id == RelationalEventId.TransactionCommitted, e =>
                {
                    if (e.EventId == RelationalEventId.TransactionStarted) begins++;
                    if (e.EventId == RelationalEventId.TransactionCommitted) { commits++; committed = watch.Elapsed; }
                    if (e is not CommandExecutedEventData executed) return;
                    var command = executed.Command;
                    if (command.CommandText.StartsWith("SELECT", StringComparison.Ordinal)) selects++;
                    if (command.CommandText == "SET TRANSACTION READ ONLY") readOnly++;
                    if (command.CommandText.Contains("p.id = ANY", StringComparison.Ordinal))
                        historyIds = ((Guid[])command.Parameters[0].Value!).Length;
                }).Options;
            await using var db = new ReservationDbContext(options);
            var start = now.AddMinutes(30);
            var interval = purpose == AvailabilityEvaluationPurpose.Interval ? new ReservationInterval(start, start.AddHours(1)) : null;
            var allocated = GC.GetTotalAllocatedBytes(true);
            watch.Start();
            var rows = await new DiscoveryCapacityBatchReader(db).ReadAsync(sites, "CAR",
                purpose == AvailabilityEvaluationPurpose.FuturePoint ? start : null, interval, default);
            watch.Stop();
            var allocationDelta = GC.GetTotalAllocatedBytes(true) - allocated;
            Assert.All(rows, r => Assert.Equal(populated ? 2 : 8, r.Calculation!.G.Exact));
            Assert.Equal((1, 1, 1), (begins, readOnly, commits));
            int expectedSelects = purpose == AvailabilityEvaluationPurpose.Current ? 6 : interval is null ? 7 : 8;
            Assert.Equal(expectedSelects + (populated ? 1 : 0), selects);
            Assert.Equal(populated ? sites.Length + 1 : 0, historyIds);
            output.WriteLine($"SAMPLE {sites.Length} {populated} {purpose} selects={selects} tx={begins}/{readOnly}/{commits} " +
                $"historyIds={historyIds} throughCommitMs={committed.TotalMilliseconds:F2} " +
                $"afterCommitMs={(watch.Elapsed - committed).TotalMilliseconds:F2} totalMs={watch.Elapsed.TotalMilliseconds:F2} " +
                $"managedBytes={allocationDelta}");
        }
    }

    private async Task ExplainOwners(ReservationDbContext db, DiscoveryCapacityScope[] sites, DateTimeOffset now)
    {
        var query = new DiscoveryFactBatchQuery(db, sites, now, sites.Select(_ => now).ToArray());
        await db.Database.OpenConnectionAsync();
        try
        {
            await using var command = query.Bookings(now, sites.Select(s => s.SiteId).ToArray()).CreateDbCommand();
            command.Connection = db.Database.GetDbConnection();
            var sql = command.CommandText;
            command.CommandText = "EXPLAIN (ANALYZE, BUFFERS, FORMAT JSON) " + sql;
            using var plan = JsonDocument.Parse((string)(await command.ExecuteScalarAsync())!);
            var root = plan.RootElement[0];
            var node = root.GetProperty("Plan");
            Assert.Equal(4 * sites.Length, node.GetProperty("Actual Rows").GetInt32());
            command.CommandText = $"SELECT sum(pg_column_size(q)) FROM ({sql}) q";
            var bytes = await command.ExecuteScalarAsync();
            output.WriteLine($"PLAN {sites.Length} params={command.Parameters.Count} compositeBytes={bytes} " +
                $"executionMs={root.GetProperty("Execution Time")} hits={node.GetProperty("Shared Hit Blocks")}");
            void Report(JsonElement n)
            {
                if (n.TryGetProperty("Relation Name", out var relation) || n.TryGetProperty("Index Name", out _))
                    output.WriteLine($"SCAN {sites.Length} {relation} {n.GetProperty("Node Type")} " +
                        $"{(n.TryGetProperty("Index Name", out var index) ? index.ToString() : "")} " +
                        $"rows/loop={n.GetProperty("Actual Rows")} loops={n.GetProperty("Actual Loops")} " +
                        $"removed/loop={(n.TryGetProperty("Rows Removed by Filter", out var removed) ? removed.GetInt32() : 0)}");
                if (n.TryGetProperty("Plans", out var children))
                    foreach (var child in children.EnumerateArray()) Report(child);
            }
            Report(node);
        }
        finally { await db.Database.CloseConnectionAsync(); }
    }

    private static DiscoveryCapacityScope Scope() => new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
        DateTimeOffset.UtcNow, [new(Guid.NewGuid(), ["CAR"], true, true)], true, true);

    [QuoteDatabaseFact]
    public async Task PostgresAv21LinkedAdmissions()
    {
        await using var db = Context();
        var reader = new DiscoveryCapacityBatchReader(db);
        var scope = Scope() with { Resources = Enumerable.Range(0, 5)
            .Select(_ => new NamedCapacityResource(Guid.NewGuid(), ["CAR"], true, true)).ToArray() };
        var slot = scope.Resources.First().SlotId;
        var now = DateTimeOffset.UtcNow;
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
        async Task Check(int? general, int? signed, bool occupied = false)
        {
            await db.SaveChangesAsync();
            var result = Assert.Single(await reader.ReadAsync([scope], "CAR", null, null, default));
            Assert.NotNull(result.Calculation);
            Assert.Equal(general, result.Calculation.GenerallyAvailableCount);
            Assert.Equal(signed, result.Calculation.WalkInAdmissibleCount);
            Assert.Equal(occupied,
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
        bike.RecordSlotScan(excluded, now);
        await Check(5, 4);
        car.RecordSlotScan(slot, now);
        await Check(4, 4, occupied: true);
        var booking = Book(scope, 2);
        db.Add(booking);
        await Check(4, 3, occupied: true);
        var arrivals = Enumerable.Range(0, 3).Select(_ => Admit()).ToList();
        db.AddRange(arrivals);
        await Check(4, 0, occupied: true);
        var fourth = Admit();
        db.Add(fourth);
        await Check(4, -1, occupied: true);
        foreach (var arrival in arrivals.Append(fourth).Append(car)) arrival.RecordDeparture(now, null);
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
        Assert.Empty(await query.Bookings(point, []).ToListAsync());
        Assert.Equal(booking.Id, (await query.Bookings(point, [scope.SiteId]).SingleAsync()).Id);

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
        Assert.Empty(await query.Bookings(point, []).ToListAsync());
        Assert.Equal("CANCELLED", (await query.Bookings(point, [scope.SiteId]).SingleAsync()).Status);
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
            if (overflow) Assert.Equal(AvailabilityMeasure.Unknown, results[0].Calculation!.G);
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
        Assert.Equal(2048, await query.Bookings(at, []).CountAsync());
        var withOwner = await query.Bookings(at, [full.SiteId]).ToListAsync();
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
            Assert.Equal(materialized, (await query.Bookings(at, []).ToArrayAsync()).Length);
            Assert.Equal(materialized, (await query.Allocations().ToArrayAsync()).Length);
            var result = await reader.ReadAsync(sites, "CAR", null, null, default);
            Assert.All(result.Take(3), r => Assert.Equal(overflow ? AvailabilityMeasure.Unknown : AvailabilityMeasure.Known(1),
                Assert.IsType<AvailabilityCalculation>(r.Calculation).G));
            Assert.Equal(1, result[3].Calculation?.GenerallyAvailableCount);
        }
        await Seed(2048);
        await Verify(2048, false);
        await Seed(7);
        await Verify(2049, true);

        var now = DateTimeOffset.UtcNow;
        db.Add(new ReservationRow { Id = Guid.NewGuid(), TenantId = sessions.TenantId, SiteId = sessions.SiteId,
            AccountId = Guid.NewGuid(), TargetSlotId = sessions.Resources.Single().SlotId, Status = "CONFIRMED",
            VehicleType = "CAR", CreatedAt = now, ExpectedStartTime = now.AddHours(1), ExpectedEndTime = now.AddHours(3),
            AcceptedOperationalPolicySnapshot = """{"Values":{"RESERVATION_PROTECTION_WINDOW":120}}""" });
        foreach (var scope in new[] { bookings, pins })
            db.Add(new ParkingSessionRow { Id = Guid.NewGuid(), TenantId = scope.TenantId, SiteId = scope.SiteId,
                CurrentSlotId = scope.Resources.Single().SlotId, VehicleType = "CAR", SessionStatus = "ACTIVE",
                EntryTime = now.AddMinutes(-5), LocationScannedAt = now, CreatedAt = now });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var reads = await reader.ReadAsync(sites.Reverse().ToArray(), "CAR", null, null, default);
        var bySite = reads.ToDictionary(r => r.SiteId, r => Assert.IsType<AvailabilityCalculation>(r.Calculation));
        var protectedBay = bySite[sessions.SiteId];
        Assert.True(protectedBay.Resources.Single().AdvanceProtection);
        Assert.Null(protectedBay.Resources.Single().ActuallyOccupied);
        Assert.Equal(0, protectedBay.G.Exact);
        Assert.Equal(AvailabilityMeasure.Unknown, protectedBay.W);
        foreach (var scope in new[] { bookings, pins })
        {
            Assert.True(bySite[scope.SiteId].Resources.Single().ActuallyOccupied);
            Assert.Equal(0, bySite[scope.SiteId].G.Exact);
            Assert.Equal(AvailabilityMeasure.Unknown, bySite[scope.SiteId].W);
        }
        Assert.Equal(1, bySite[free.SiteId].W.Exact);
        var overlap = new ReservationInterval(now.AddMinutes(65), now.AddMinutes(95));
        var interval = Assert.Single(await reader.ReadAsync([sessions], "CAR", null, overlap, default));
        Assert.Equal(0, interval.Calculation!.B.Exact);
        Assert.Empty(db.ChangeTracker.Entries());
    }

    [QuoteDatabaseFact]
    public async Task PostgresOwnerWitnessesAreIndependentOfBothMaterializedPrefixes()
    {
        await using var db = Context();
        var at = DateTimeOffset.UtcNow;
        foreach (var admission in new[] { true, false })
        {
            var scope = Scope();
            var ids = Enumerable.Range(0, 2050).Select(_ => Guid.NewGuid()).ToArray();
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO reservations(id,tenant_id,site_id,account_id,vehicle_type,status,expected_start_time,expected_end_time)
                SELECT id,{scope.TenantId},{scope.SiteId},gen_random_uuid(),'CAR','COMPLETED',
                    now()-interval '2 hours',now()-interval '1 hour' FROM unnest({ids}) id
                """);
            if (admission)
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO parking_sessions(tenant_id,site_id,vehicle_type,reservation_id)
                    SELECT {scope.TenantId},{scope.SiteId},'CAR',id FROM unnest({ids}) id
                    """);
            else
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO slot_allocations(tenant_id,site_id,slot_id,reservation_id,allocated_start_time,allocated_end_time,allocation_status)
                    SELECT {scope.TenantId},{scope.SiteId},gen_random_uuid(),id,now()-interval '1 hour',
                        now()+interval '1 hour','RESERVED' FROM unnest({ids}) id
                    """);

            var query = new DiscoveryFactBatchQuery(db, [scope], at, [at]);
            var prefix = admission
                ? (await query.Sessions().ToArrayAsync()).Select(v => v.ReservationId!.Value).ToArray()
                : (await query.Allocations().ToArrayAsync()).Select(a => a.ReservationId!.Value).ToArray();
            Assert.Equal(2049, prefix.Length);
            var omitted = Assert.Single(ids.Except(prefix));
            // Choose the actual omitted identity and one present identity. Only these two owners
            // qualify; every temporal base claim has already ended. No row order is assumed.
            Guid[] qualifying = [omitted, prefix[0]];
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE reservations SET status='PARKING' WHERE id = ANY({qualifying})
                """);
            var selected = await query.Bookings(at, [scope.SiteId]).ToArrayAsync();
            Assert.Equal(2, selected.Length);
            Assert.True(qualifying.ToHashSet().SetEquals(selected.Select(r => r.Id)));
            Assert.Equal(admission ? 0 : 2, await query.Bookings(at, []).CountAsync());
        }
    }

    [QuoteDatabaseFact]
    public async Task PostgresForeignOwnerCannotResolveALocatedSessionsPin()
    {
        await using var db = Context();
        var scope = Scope();
        var now = DateTimeOffset.UtcNow;
        var slot = scope.Resources.Single().SlotId;
        var owner = new ReservationRow { Id = Guid.NewGuid(), TenantId = Guid.NewGuid(), SiteId = scope.SiteId,
            AccountId = Guid.NewGuid(), VehicleType = "CAR", Status = "PARKING", TargetSlotId = slot,
            ExpectedStartTime = now.AddHours(-2), ExpectedEndTime = now.AddHours(-1), CreatedAt = now.AddDays(-1) };
        db.Add(owner);
        await db.SaveChangesAsync();
        var visit = new ParkingSessionRow { Id = Guid.NewGuid(), TenantId = scope.TenantId, SiteId = scope.SiteId,
            ReservationId = owner.Id, CurrentSlotId = slot, EntryTime = now.AddMinutes(-30),
            LocationScannedAt = now.AddMinutes(-15), VehicleType = "CAR", SessionStatus = "ACTIVE", CreatedAt = now.AddHours(-1) };
        db.Add(visit);
        await db.SaveChangesAsync();
        db.Add(new SlotAllocationRow { Id = Guid.NewGuid(), TenantId = scope.TenantId, SiteId = scope.SiteId,
            ReservationId = owner.Id, ParkingSessionId = visit.Id, SlotId = slot, AllocationStatus = "OCCUPIED",
            AllocatedStartTime = now.AddHours(-1), AllocatedEndTime = now.AddHours(1), CreatedAt = now.AddHours(-2) });
        await db.SaveChangesAsync();
        var query = new DiscoveryFactBatchQuery(db, [scope], now, [now]);
        Assert.Empty(await query.Bookings(now, [scope.SiteId]).ToArrayAsync());
        var result = Assert.Single(await new DiscoveryCapacityBatchReader(db).ReadAsync([scope], "CAR", null, null, default));
        Assert.True(result.Calculation!.Resources.Single().ActuallyOccupied);
        Assert.Equal(0, result.Calculation.G.Exact);
        Assert.Equal(AvailabilityMeasure.AtLeast(-1), result.Calculation.W);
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
        var oldA = Site(a, 1, false, 4);
        var oldB = Site(b, 1, false, 2);
        db.AddRange(oldA, oldB, Site(a, 2, true, 2), Site(b, 2, true, 4));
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
        var point = start.AddHours(-4);
        var early = await reader.ReadAsync([a], "CAR", point.AddSeconds(-1), null, default);
        Assert.Equal(1, early[0].Calculation?.GenerallyAvailableCount);
        var result = await reader.ReadAsync([a,b,c,bad,held], "CAR", point, null, default);
        Assert.Equal(0, result[0].Calculation?.GenerallyAvailableCount);
        Assert.Equal(1, result[1].Calculation?.GenerallyAvailableCount);
        Assert.All(result.Skip(2), r => Assert.Null(r.Calculation?.GenerallyAvailableCount));
        var atTwo = Assert.Single(await reader.ReadAsync([b], "CAR", start.AddHours(-2), null, default));
        Assert.Equal(0, atTwo.Calculation?.GenerallyAvailableCount);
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
