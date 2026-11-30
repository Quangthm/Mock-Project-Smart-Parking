using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SmartParking.OperationService.Application.Discovery;
using SmartParking.OperationService.Application.Reservations;
using SmartParking.OperationService.Domain.Entities;
using SmartParking.OperationService.Domain.Reservations;
using SmartParking.OperationService.Persistence;
using SmartParking.OperationService.Persistence.Repositories;

namespace SmartParking.OperationService.Tests;

public sealed class DiscoveryCapacityBatchTests
{
    private static readonly DateTimeOffset At = new(2026, 11, 29, 6, 15, 0, TimeSpan.Zero);
    private readonly Guid tenant = Guid.NewGuid();
    private readonly Guid site = Guid.NewGuid();
    private readonly Guid bay = Guid.NewGuid();

    private DiscoveryCapacityScope Scope() => new(tenant, site, Guid.NewGuid(), At.AddSeconds(-2),
        [new(bay, ["CAR"], true, true)], new HashSet<Guid>(), true);

    private static ReservationDbContext Context(string? connection = null) => new(new DbContextOptionsBuilder<ReservationDbContext>()
        .UseNpgsql(connection ?? "Host=localhost;Database=unused").Options);

    [Fact]
    public async Task ProviderBindsExactPairsAndBoundedFactFamiliesWithoutOpeningConnection()
    {
        await using var db = Context();
        var other = Scope() with { TenantId = Guid.NewGuid(), SiteId = Guid.NewGuid() };
        DiscoveryCapacityScope[] scopes = [Scope(), other];
        var query = new DiscoveryFactBatchQuery(db, scopes, At, [At.AddHours(1), At.AddHours(2)]);
        using var bookings = query.Bookings([(tenant, site, Guid.NewGuid())], At).CreateDbCommand();
        using var sessions = query.Sessions().CreateDbCommand();
        using var pins = query.Allocations().CreateDbCommand();
        using var quotas = query.Quotas("MOTORCYCLE").CreateDbCommand();
        foreach (var command in new[] { bookings, sessions, pins, quotas })
        {
            Assert.Contains("f.tenant_id = scope.tenant AND f.site_id = scope.site", command.CommandText);
            Assert.Contains("LIMIT @limit", command.CommandText);
            Assert.Equal(new[] { tenant, other.TenantId }, command.Parameters["tenants"].Value);
            Assert.Equal(new[] { site, other.SiteId }, command.Parameters["sites"].Value);
            Assert.Equal(2049, command.Parameters["limit"].Value);
        }
        Assert.Contains("jsonb_typeof", bookings.CommandText);
        Assert.Contains("ELSE true END", bookings.CommandText);
        Assert.DoesNotContain("f.vehicle_type =", sessions.CommandText);
        Assert.Equal("MOTORCYCLE", quotas.Parameters["category"].Value);
        var reader = new DiscoveryCapacityBatchReader(db);
        Assert.Empty(await reader.ReadAsync([], "CAR", null, null, default));
        await Assert.ThrowsAsync<ArgumentException>(() => reader.ReadAsync([scopes[0], scopes[0]], "CAR", null, null, default));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            reader.ReadAsync(scopes, "CAR", null, null, new CancellationToken(true)));
    }

    private static DiscoveryVisibleInventory Manifest(DiscoveryCapacityScope scope,
        params DiscoveryVisibleResource[] rows) => new(scope.TenantId, scope.SiteId, scope.ConfigurationVersion,
            scope.FacilityObservedAt, "CAR", null, null, true, rows);

    // Use the same membership check, snapshot and result envelope as the batched reader.
    private static DiscoveryCapacityResult EvaluateScope(DiscoveryCapacityScope scope, AvailabilityTarget target,
        ParkingSessionRow[] visits, params ReservationRow[] bookings)
    {
        var point = target.Purpose == AvailabilityEvaluationPurpose.Current ? (DateTimeOffset?)null : target.TargetAt;
        DiscoveryCapacityBatchReader.ValidateScopes([scope], target.VehicleType, point, target.RequestedStay, default);
        var evidence = bookings.ToDictionary(b => b.Id, b => AcceptedProtectionEvidence.Read(b.AcceptedOperationalPolicySnapshot));
        var calculation = DiscoveryCapacitySnapshot.Calculate(scope, target, null, false, [], bookings, visits,
            [], evidence, new Dictionary<Guid, OperationalPolicyRow>(), default);
        return new(scope, target.EvaluatedAt, calculation);
    }

    [Theory]
    [InlineData("current")]
    [InlineData("point")]
    [InlineData("interval")]
    public void VisibleCarModelPreservesOrdinaryRowsAndSiteTotals(string mode)
    {
        var ordinary = Enumerable.Range(0, 5).Select(_ => new NamedCapacityResource(Guid.NewGuid(), ["CAR"], true, true)).ToArray();
        var first = ordinary[0].SlotId;
        var scope = Scope() with { Resources = ordinary, PhysicallyOccupied = new HashSet<Guid> { first } };
        var backup = new DiscoveryVisibleResource(Guid.NewGuid(), "CAR", true, true);
        var maintenance = new DiscoveryVisibleResource(Guid.NewGuid(), "CAR", false, false);
        var motorcycle = new DiscoveryVisibleResource(Guid.NewGuid(), "MOTORCYCLE", true, false);
        DiscoveryVisibleResource[] visible = [.. ordinary.Select(r => new DiscoveryVisibleResource(r.SlotId, "CAR", true, false)),
            backup, maintenance, motorcycle];
        var point = mode == "current" ? At : At.AddHours(6);
        var stay = mode == "interval" ? new ReservationInterval(point, point.AddHours(1)) : null;
        var target = new AvailabilityTarget(AvailabilityTarget.PurposeFor(mode == "current" ? null : point, stay), "CAR", At,
            point, TimeSpan.FromHours(4), stay, stay, stay is null ? null : true);
        var manifest = Manifest(scope, visible) with { TargetAt = mode == "current" ? null : point, RequestedStay = stay };
        var occupant = new ParkingSessionRow { Id = Guid.NewGuid(), TenantId = tenant, SiteId = site, VehicleType = "CAR",
            SessionStatus = "ACTIVE", CurrentSlotId = first, EntryTime = At.AddHours(-1) };
        var booking = new ReservationRow { Id = Guid.NewGuid(), TenantId = tenant, SiteId = site, VehicleType = "CAR",
            Status = "CONFIRMED", TargetSlotId = first, ExpectedStartTime = At.AddHours(2), ExpectedEndTime = At.AddHours(3),
            AcceptedOperationalPolicySnapshot = """{"Values":{"RESERVATION_PROTECTION_WINDOW":240}}""" };
        var baseline = EvaluateScope(scope, target, [occupant], booking);
        Assert.Null(baseline.VisibleInventoryComplete);
        DiscoveryCapacityResult Read(DiscoveryVisibleInventory view) =>
            EvaluateScope(scope with { VisibleInventory = view }, target, [occupant], booking);
        var result = Read(manifest);
        Assert.True(result.VisibleInventoryComplete);
        Assert.Equal(8, manifest.Resources.Count);
        var calculation = Assert.IsType<AvailabilityCalculation>(result.Calculation);
        Assert.Equal(ordinary.Select(r => r.SlotId), calculation.Resources.Select(r => r.SlotId));
        var s1 = calculation.Resources[0];
        Assert.True(s1.ActuallyOccupied);
        Assert.All(calculation.Resources.Skip(1), row => Assert.True(row.GenerallyAvailable));
        if (mode == "current")
        {
            Assert.True(s1.AdvanceProtection);
            Assert.Equal("PROTECTED", s1.Overlay);
            Assert.False(s1.GenerallyAvailable);
            Assert.Equal(4, calculation.GenerallyAvailableCount);
            Assert.Equal(3, calculation.WalkInAdmissibleCount);
            var withoutClaim = EvaluateScope(scope with { VisibleInventory = manifest }, target, [occupant]).Calculation;
            Assert.Equal(4, withoutClaim?.WalkInAdmissibleCount);
        }
        else
        {
            Assert.False(s1.OccupiedAtTarget);
            Assert.Equal(mode == "interval" ? (int?)null : 5, calculation.GenerallyAvailableCount);
            Assert.Equal(5, calculation.G.Minimum);
            Assert.Null(calculation.WalkInAdmissibleCount);
        }
        Assert.Equal(mode == "interval" ? 5 : (int?)null, calculation.BookableCount);
        Assert.All(calculation.Resources, row => Assert.Equal(mode == "interval" ? true : (bool?)null, row.IntervalCompatible));

        // The caller may see just a floor or only exclusions. Ordinary membership stays site-wide.
        var floor = manifest with { Complete = false, Resources = [visible[1], maintenance] };
        var partial = Read(floor);
        var siteRows = calculation.Resources.ToDictionary(r => r.SlotId);
        var floorRows = floor.Resources.Select(r => siteRows.GetValueOrDefault(r.SlotId)).ToArray();
        Assert.Equal(ordinary[1].SlotId, floorRows[0]?.SlotId);
        Assert.Null(floorRows[1]);
        var restricted = Read(manifest with { Resources = [backup] });
        Assert.False(partial.VisibleInventoryComplete);
        Assert.True(restricted.VisibleInventoryComplete);
        foreach (var comparison in new[] { baseline, partial, restricted })
        {
            var other = Assert.IsType<AvailabilityCalculation>(comparison.Calculation);
            Assert.Equal(calculation.Resources.ToArray(), other.Resources.ToArray());
            Assert.Equal(calculation.GenerallyAvailableCount, other.GenerallyAvailableCount);
            Assert.Equal(calculation.WalkInAdmissibleCount, other.WalkInAdmissibleCount);
            Assert.Equal(calculation.BookableCount, other.BookableCount);
        }
        var incomplete = EvaluateScope(scope with { VisibleInventory = manifest, InventoryComplete = false }, target, [occupant], booking);
        Assert.True(incomplete.VisibleInventoryComplete);
        Assert.False(incomplete.Calculation!.InventoryComplete);
        Assert.Null(incomplete.Calculation.GenerallyAvailableCount);
        Assert.Null(incomplete.Calculation.WalkInAdmissibleCount);
        Assert.Null(incomplete.Calculation.BookableCount);
    }

    [Fact]
    public void VisibleExclusionsNeedIndependentEvidenceForHeadroomAndRelease()
    {
        var target = new AvailabilityTarget(AvailabilityEvaluationPurpose.Current, "CAR", At, At, null);
        var excluded = Guid.NewGuid();
        var scope = Scope() with { ExcludedWithPossibleOccupants = new HashSet<Guid> { excluded } };
        var ordinary = new DiscoveryVisibleResource(bay, "CAR", true, false);
        var inactive = new DiscoveryVisibleResource(Guid.NewGuid(), "CAR", false, false);
        var unknown = new DiscoveryVisibleResource(Guid.NewGuid(), null, null, null);
        var maintenance = new DiscoveryVisibleResource(excluded, "CAR", false, false);
        var manifest = Manifest(scope, ordinary, inactive, unknown, maintenance);
        var visits = Enumerable.Range(0, 2).Select(_ => new ParkingSessionRow { Id = Guid.NewGuid(), TenantId = tenant,
            SiteId = site, EntryTime = At.AddHours(-1), VehicleType = "CAR", SessionStatus = "ACTIVE" }).ToArray();
        Assert.Null(EvaluateScope(scope, target, visits).Calculation?.WalkInAdmissibleCount);
        scope = scope with { VisibleInventory = manifest };
        var visibleOnly = EvaluateScope(scope, target, visits);
        Assert.Equal(1, visibleOnly.Calculation?.GenerallyAvailableCount);
        Assert.Null(visibleOnly.Calculation?.WalkInAdmissibleCount);
        Assert.Equal(bay, Assert.Single(visibleOnly.Calculation!.Resources).SlotId);
        Assert.False(inactive.Eligible);
        Assert.Null(unknown.Eligible);
        var knownIds = manifest.Resources.Select(r => r.SlotId).ToHashSet();
        Assert.Contains(excluded, knownIds);
        var unregistered = Guid.NewGuid();
        Assert.DoesNotContain(unregistered, knownIds);
        Assert.DoesNotContain(visibleOnly.Calculation.Resources, r => r.SlotId == unregistered);
        Assert.Null(EvaluateScope(scope with { PhysicallyOccupied = null }, target, visits).Calculation);
        Assert.Null(EvaluateScope(scope with { PhysicallyOccupied = new HashSet<Guid> { bay } }, target, visits).Calculation);
        var located = new ParkingSessionRow { Id = Guid.NewGuid(), TenantId = tenant, SiteId = site,
            EntryTime = At.AddHours(-1), CurrentSlotId = excluded, VehicleType = "CAR", SessionStatus = "ACTIVE" };
        ParkingSessionRow[] correlated = [.. visits, located];
        Assert.Equal(-1, EvaluateScope(scope, target, correlated).Calculation?.WalkInAdmissibleCount);
        var claim = new ReservationRow { Id = Guid.NewGuid(), TenantId = tenant, SiteId = site, VehicleType = "CAR",
            Status = "CONFIRMED", TargetSlotId = excluded, ExpectedStartTime = At.AddHours(2), ExpectedEndTime = At.AddHours(3),
            AcceptedOperationalPolicySnapshot = """{"Values":{"RESERVATION_PROTECTION_WINDOW":240}}""" };
        Assert.Null(EvaluateScope(scope, target, correlated, claim).Calculation?.WalkInAdmissibleCount);
        Assert.Equal("CONFIRMED", claim.Status);
        claim.Status = "CANCELLED";
        Assert.Equal(-1, EvaluateScope(scope, target, correlated, claim).Calculation?.WalkInAdmissibleCount);
    }

    [Fact]
    public async Task ReaderRejectsInvalidMembershipAndOversizedUnionBeforeDatabaseAccess()
    {
        await using var db = Context();
        var reader = new DiscoveryCapacityBatchReader(db);
        var scope = Scope();
        var row = new DiscoveryVisibleResource(bay, "CAR", true, false);
        var view = Manifest(scope, row);
        Task Reject(params DiscoveryCapacityScope[] scopes) => Assert.ThrowsAsync<ArgumentException>(() =>
            reader.ReadAsync(scopes, "CAR", null, null, default));
        foreach (var invalid in new[] {
            view with { TenantId = Guid.NewGuid() }, view with { SiteId = Guid.NewGuid() },
            view with { ConfigurationVersion = Guid.NewGuid() }, view with { FacilityObservedAt = At.AddDays(-1) },
            view with { RequestedCategory = "MOTORCYCLE" }, view with { TargetAt = At.AddHours(1) },
            view with { RequestedStay = new ReservationInterval(At, At.AddHours(1)) },
            Manifest(scope, row, row), Manifest(scope, row with { SlotId = Guid.Empty }),
            Manifest(scope, row with { VehicleType = "CAR,MOTORCYCLE" }), Manifest(scope, row with { VehicleType = "MOTORCYCLE" }),
            Manifest(scope, row with { FixedBackup = true }), Manifest(scope, row with { Eligible = false }),
            Manifest(scope, row with { SlotId = Guid.NewGuid() }) })
            await Reject(scope with { VisibleInventory = invalid });
        await Reject(scope with { Resources = [new(bay, ["CAR", "MOTORCYCLE"], true, true)] });
        await Reject(scope with { ExcludedWithPossibleOccupants = new HashSet<Guid> { bay } });
        var hidden = row with { SlotId = Guid.NewGuid(), Eligible = false };
        var other = scope with { SiteId = Guid.NewGuid(), Resources = [new(hidden.SlotId, ["CAR"], true, true)] };
        await Reject(scope with { VisibleInventory = Manifest(scope, hidden) }, other);

        var excluded = Enumerable.Range(0, 2048).Select(_ => hidden with { SlotId = Guid.NewGuid() }).ToArray();
        await Reject(scope with { VisibleInventory = Manifest(scope, excluded) });
        var atLimit = Manifest(scope, [row, .. excluded.Take(2047)]);
        DiscoveryCapacityBatchReader.ValidateScopes([scope with { VisibleInventory = atLimit }], "CAR", null, null, default);

        // Legacy isolation fixtures deliberately reuse a local ID across otherwise disjoint owners.
        var scopedTwin = scope with { TenantId = Guid.NewGuid(), SiteId = Guid.NewGuid() };
        DiscoveryCapacityBatchReader.ValidateScopes([scope, scopedTwin], "CAR", null, null, default);
        await Reject(scope with { VisibleInventory = view }, scopedTwin);
    }

    [Fact]
    public void RecoveryRequiresTheAcceptedRevisionIdentityScopeAndEffectiveTime()
    {
        var platform = new OperationalPolicyRow { Id = Guid.NewGuid(), Version = 1, EffectiveFrom = At.AddDays(-10),
            EffectiveUntil = At.AddDays(-1), UpdatedAt = At.AddDays(-1), ReservationProtectionWindowHours = 4,
            OverrideBounds = """{"RESERVATION_PROTECTION_WINDOW":{"minimum":0,"maximum":360},"UNRELATED":"bad"}""" };
        var local = new OperationalPolicyRow { Id = Guid.NewGuid(), Version = 2, TenantId = tenant, SiteId = site,
            EffectiveFrom = platform.EffectiveFrom, EffectiveUntil = platform.EffectiveUntil, UpdatedAt = platform.UpdatedAt };
        var history = new[] { platform, local }.ToDictionary(p => p.Id);
        var booking = new ReservationRow { TenantId = tenant, SiteId = site, CreatedAt = At.AddDays(-2) };
        var json = JsonSerializer.Serialize(new { Platform = new { platform.Id, platform.Version },
            Site = new { local.Id, local.Version } });
        var evidence = AcceptedProtectionEvidence.Read(json);
        TimeSpan? Recover() => DiscoveryCapacityPolicies.Accepted(booking, evidence, history, []);
        Assert.Equal(TimeSpan.FromHours(4), Recover());
        local.ReservationProtectionWindowHours = 0;
        Assert.Equal(TimeSpan.Zero, Recover());
        local.ReservationProtectionWindowHours = 7;
        Assert.Null(Recover());
        local.ReservationProtectionWindowHours = 4;
        local.TenantId = Guid.NewGuid();
        Assert.Null(Recover());
        local.TenantId = tenant;
        local.Version++;
        Assert.Null(Recover());
        local.Version--;
        booking.CreatedAt = platform.EffectiveUntil!.Value;
        Assert.Null(Recover());
        Assert.Null(DiscoveryCapacityPolicies.Accepted(booking, AcceptedProtectionEvidence.Read("["), history, []));
        var resolved = AcceptedProtectionEvidence.Read("""{"Values":{"RESERVATION_PROTECTION_WINDOW":120}}""");
        Assert.Equal(TimeSpan.FromHours(2), DiscoveryCapacityPolicies.Accepted(booking, resolved, history, []));
    }

    [Fact]
    public void PurposeUsesOnlyApplicablePolicyAndBuffersTheRequestedEndOnce()
    {
        var platform = new OperationalPolicyRow { Id = Guid.NewGuid(), Version = 1, MinReservationDurationMinutes = 15,
            MaxReservationDurationHours = 4, MaxAdvanceBookingDays = 1, InterBookingBufferMinutes = 5 };
        var local = new OperationalPolicyRow { Id = Guid.NewGuid(), TenantId = tenant, SiteId = site, Version = 1 };
        var stay = new ReservationInterval(At.AddHours(1), At.AddHours(2));
        Assert.Null(DiscoveryCapacityPolicies.Duration(platform, local, DiscoveryCapacityPolicies.Projection));
        var effective = DiscoveryCapacityPolicies.EffectiveStay(stay, At, platform, local, out var allowed);
        Assert.True(allowed);
        Assert.Equal(stay.End.AddMinutes(5), effective?.End);
        platform.OccupancyValidityTimespanHours = 4;
        Assert.Equal(TimeSpan.FromHours(4), DiscoveryCapacityPolicies.Duration(platform, local, DiscoveryCapacityPolicies.Projection));
        local.InterBookingBufferMinutes = 10;
        Assert.Null(DiscoveryCapacityPolicies.EffectiveStay(stay, At, platform, local, out allowed));
        Assert.Null(allowed);
    }

    [Fact]
    public void IncompleteOrContradictorySiteEvidenceCannotSupplyAnExactCount()
    {
        var scope = Scope();
        var target = new AvailabilityTarget(AvailabilityEvaluationPurpose.Current, "CAR", At, At, null);
        AvailabilityCalculation? Read(DiscoveryCapacityScope input, ParkingSessionRow[] visits,
            StructureSiteStateRow? state = null, bool held = false) => DiscoveryCapacitySnapshot.Calculate(input,
            target, state, held, [], [], visits, [], new Dictionary<Guid, AcceptedProtectionEvidence>(),
            new Dictionary<Guid, OperationalPolicyRow>(), default);
        Assert.Equal(1, Read(scope, [])?.GenerallyAvailableCount);
        Assert.Equal(0, Read(scope with { Resources = [] }, [])?.GenerallyAvailableCount);
        Assert.Null(Read(scope with { InventoryComplete = false }, [])?.GenerallyAvailableCount);
        Assert.Null(Read(scope, [], held: true));
        Assert.Null(Read(scope, [], new() { TenantId = Guid.NewGuid(), SiteId = site, Active = true }));
        Assert.Equal(0, Read(scope, [], new() { TenantId = tenant, SiteId = site, Active = false })?.GenerallyAvailableCount);
        var visit = new ParkingSessionRow { Id = Guid.NewGuid(), EntryTime = At.AddMinutes(-1), CurrentSlotId = bay,
            SiteId = site, TenantId = tenant, VehicleType = "MOTORCYCLE" };
        Assert.Null(Read(scope, [visit]));
        var occupied = scope with { PhysicallyOccupied = new HashSet<Guid> { bay } };
        Assert.Equal(0, Read(occupied, [visit])?.GenerallyAvailableCount);
        Assert.Null(Read(occupied, Enumerable.Repeat(visit, 2049).ToArray()));
        visit.TenantId = Guid.NewGuid();
        Assert.Null(Read(occupied, [visit]));
    }

    [Fact]
    public void UnlocatedCountingRequiresScopeLifecycleAndIdentifiablePhysicalOccupation()
    {
        var scope = Scope() with { Resources = [new(bay, ["CAR"], true, true)] };
        var visitor = new ParkingSessionRow { Id = Guid.NewGuid(), EntryTime = At.AddMinutes(-1),
            TenantId = tenant, SiteId = site, VehicleType = "CAR", SessionStatus = "ACTIVE" };
        AvailabilityCalculation? Read(DiscoveryCapacityScope input, params ParkingSessionRow[] visits) =>
            DiscoveryCapacitySnapshot.Calculate(input, new(AvailabilityEvaluationPurpose.Current, "CAR", At, At, null), null, false,
                [], [], visits, [], new Dictionary<Guid, AcceptedProtectionEvidence>(), new Dictionary<Guid, OperationalPolicyRow>(), default);
        Assert.Equal(0, Read(scope, visitor)?.WalkInAdmissibleCount);
        Assert.Null(Read(scope, visitor, visitor));
        Assert.Null(Read(scope with { PhysicallyOccupied = new HashSet<Guid> { bay } }, visitor));
        var excludedBay = Guid.NewGuid();
        var excluded = scope with { ExcludedWithPossibleOccupants = new HashSet<Guid> { excludedBay } };
        Assert.Equal(1, Read(excluded, visitor)?.GenerallyAvailableCount);
        Assert.Null(Read(excluded, visitor)?.WalkInAdmissibleCount);
        var located = new ParkingSessionRow { Id = Guid.NewGuid(), EntryTime = At.AddMinutes(-3),
            TenantId = tenant, SiteId = site, VehicleType = "CAR", CurrentSlotId = excludedBay, SessionStatus = "ACTIVE" };
        Assert.Equal(0, Read(excluded, visitor, located)?.WalkInAdmissibleCount);
        visitor.SessionStatus = "COMPLETED";
        Assert.Null(Read(scope, visitor)?.WalkInAdmissibleCount);
    }

    [Theory]
    [InlineData(-1, 57)]
    [InlineData(0, 56)]
    [InlineData(119, 56)]
    public void SnapshotUsesAcceptedWindowForCurrentCountAndAllowsEarlierStay(int offsetMinutes, int expected)
    {
        var scope = Scope() with { Resources = Enumerable.Range(0, 56).Select(_ => new NamedCapacityResource(Guid.NewGuid(), ["CAR"], true, true))
            .Append(new(bay, ["CAR"], true, true)).ToArray() };
        var row = new ReservationRow { Id = Guid.NewGuid(), SiteId = site, TenantId = tenant, TargetSlotId = bay,
            VehicleType = "CAR", Status = "CONFIRMED", ExpectedStartTime = At.AddHours(4), ExpectedEndTime = At.AddHours(6) };
        var point = At.AddMinutes(offsetMinutes);
        var evidence = new Dictionary<Guid, AcceptedProtectionEvidence> { [row.Id] =
            AcceptedProtectionEvidence.Read("""{"Values":{"RESERVATION_PROTECTION_WINDOW":240}}""") };
        AvailabilityCalculation? Run(AvailabilityTarget target) => DiscoveryCapacitySnapshot.Calculate(scope,
            target, null, false, [], [row], [], [], evidence, new Dictionary<Guid, OperationalPolicyRow>(), default);
        Assert.Equal(expected, Run(new(AvailabilityEvaluationPurpose.Current, "CAR", point, point, null))?.GenerallyAvailableCount);
        var stay = new ReservationInterval(At.AddMinutes(45), At.AddHours(2).AddMinutes(45));
        Assert.Equal(57, Run(new(AvailabilityEvaluationPurpose.Interval, "CAR", At, stay.Start, null, stay, stay, true))?.BookableCount);
    }

    [QuoteDatabaseFact]
    public async Task PostgresFiltersCommercialHoldsAndKeepsUncertainProtectionAndFiniteOwners()
    {
        await using var db = Context(Environment.GetEnvironmentVariable("SMARTPARK_QUOTE_TEST_DB"));
        var instant = DateTimeOffset.UtcNow.AddHours(1);
        var at = instant.AddTicks(-instant.UtcTicks % 10);
        ReservationRow Row(string status, DateTimeOffset start, DateTimeOffset end) => new()
        {
            Id = Guid.NewGuid(), AccountId = Guid.NewGuid(), TenantId = tenant, SiteId = site,
            TargetSlotId = bay, VehicleType = "CAR", Status = status, ExpectedStartTime = start,
            ExpectedEndTime = end, CreatedAt = at.AddHours(-2)
        };
        var live = Row("PENDING_PAYMENT", at.AddHours(2), at.AddHours(3));
        live.HoldExpiresAt = at.AddMinutes(1);
        var expired = Row("PENDING_PAYMENT", live.ExpectedStartTime, live.ExpectedEndTime);
        expired.HoldExpiresAt = at;
        var missingH = Row("PENDING_PAYMENT", live.ExpectedStartTime, live.ExpectedEndTime);
        var uncertain = Row("CONFIRMED", at.AddDays(1), at.AddDays(2));
        uncertain.AcceptedOperationalPolicySnapshot = """{"Values":{"RESERVATION_PROTECTION_WINDOW":"invalid"}}""";
        var tail = Row("PARKING", at.AddHours(-1), at);
        var terminal = Row("COMPLETED", live.ExpectedStartTime, live.ExpectedEndTime);
        var cancelled = Row("CANCELLED", live.ExpectedStartTime, live.ExpectedEndTime);
        var allocation = new SlotAllocationRow { Id = Guid.NewGuid(), TenantId = tenant, SiteId = site, SlotId = bay,
            ReservationId = tail.Id, AllocatedStartTime = at.AddMinutes(-30), AllocatedEndTime = at.AddHours(1),
            AllocationStatus = "RESERVED", CreatedAt = at.AddMinutes(-35) };
        db.AddRange(live, expired, missingH, uncertain, tail, terminal, cancelled);
        await db.SaveChangesAsync();
        db.Add(allocation);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var query = new DiscoveryFactBatchQuery(db, [Scope()], at, [at]);
        var pin = Assert.Single(await query.Allocations().ToArrayAsync());
        var bookings = await query.Bookings([(tenant, site, pin.ReservationId!.Value)], at).ToArrayAsync();
        Assert.True(new HashSet<Guid> { live.Id, missingH.Id, uncertain.Id, tail.Id }.SetEquals(bookings.Select(r => r.Id)));
        Assert.DoesNotContain(await query.Bookings([(Guid.NewGuid(), site, tail.Id)], at).ToArrayAsync(), r => r.Id == tail.Id);
        var released = (tenant, site, cancelled.Id);
        Assert.DoesNotContain(await query.Bookings([released], at).ToArrayAsync(), r => r.Id == cancelled.Id);
        Assert.Contains(await query.Bookings([released], at, new HashSet<(Guid, Guid, Guid)> { released }).ToArrayAsync(),
            r => r.Id == cancelled.Id);
        var after = new DiscoveryFactBatchQuery(db, [Scope()], allocation.AllocatedEndTime, [allocation.AllocatedEndTime]);
        Assert.Empty(await after.Allocations().ToArrayAsync());
        Assert.Empty(db.ChangeTracker.Entries());
    }

    [QuoteDatabaseFact]
    public async Task PostgresUsesOneSnapshotAcrossTwoSitesWhilePhysicalStateChanges()
    {
        var connection = Environment.GetEnvironmentVariable("SMARTPARK_QUOTE_TEST_DB")!;
        await using var writer = Context(connection);
        var first = Scope();
        var second = first with { TenantId = Guid.NewGuid(), SiteId = Guid.NewGuid() };
        var inserted = false;
        var observer = new DiscoveryBatchCommandObserver(async (command, ct) =>
        {
            if (inserted) return;
            await using var mode = command.Connection!.CreateCommand();
            mode.Transaction = command.Transaction;
            mode.CommandText = "SELECT current_setting('transaction_isolation') || '/' || current_setting('transaction_read_only')";
            Assert.Equal("repeatable read/on", await mode.ExecuteScalarAsync(ct));
            var past = DateTimeOffset.UtcNow.AddMinutes(-1);
            writer.Add(new ParkingSessionRow { Id = Guid.NewGuid(), TenantId = tenant, SiteId = site,
                VehicleType = "CAR", SessionStatus = "ACTIVE", EntryTime = past, CurrentSlotId = bay, LocationScannedAt = past, CreatedAt = past });
            await writer.SaveChangesAsync(ct);
            inserted = true;
        });
        await using var db = new ReservationDbContext(new DbContextOptionsBuilder<ReservationDbContext>()
            .UseNpgsql(connection).AddInterceptors(observer).Options);
        var reader = new DiscoveryCapacityBatchReader(db);
        var before = await reader.ReadAsync([first, second], "CAR", null, null, default);
        Assert.True(inserted);
        Assert.All(before, r => Assert.Equal(1, r.Calculation?.GenerallyAvailableCount));
        Assert.Equal(6, observer.Selects);
        var after = await reader.ReadAsync([first, second], "CAR", null, null, default);
        Assert.Null(after[0].Calculation);
        Assert.Equal(1, after[1].Calculation?.GenerallyAvailableCount);
        var occupied = first with { PhysicallyOccupied = new HashSet<Guid> { bay } };
        Assert.Equal(0, (await reader.ReadAsync([occupied], "CAR", null, null, default))[0].Calculation?.GenerallyAvailableCount);
        Assert.Empty(db.ChangeTracker.Entries());
        Assert.Null(db.Database.CurrentTransaction);
    }

    [QuoteDatabaseFact]
    public async Task PostgresReadsAcceptedLookaheadAndIsolatesTwoTenantsAndPhysicalEvidence()
    {
        await using var db = Context(Environment.GetEnvironmentVariable("SMARTPARK_QUOTE_TEST_DB"));
        var reader = new DiscoveryCapacityBatchReader(db);
        var point = DateTimeOffset.UtcNow.AddHours(1);
        point = point.AddTicks(-point.UtcTicks % 10);
        var first = Scope() with { FacilityObservedAt = point.AddHours(-1) };
        var other = first with { SiteId = Guid.NewGuid(), TenantId = Guid.NewGuid(), ConfigurationVersion = Guid.NewGuid() };
        ReservationRow Row(Guid owner, Guid location, string? json) => new()
        {
            Id = Guid.NewGuid(), AccountId = Guid.NewGuid(), TenantId = owner, SiteId = location,
            TargetSlotId = bay, ExpectedStartTime = point.AddHours(4), ExpectedEndTime = point.AddHours(6),
            CreatedAt = point.AddDays(-1), VehicleType = "CAR", Status = "CONFIRMED", AcceptedOperationalPolicySnapshot = json
        };
        db.AddRange(Row(tenant, site, """{"Values":{"RESERVATION_PROTECTION_WINDOW":240}}"""),
            Row(other.TenantId, other.SiteId, """{"Values":{"RESERVATION_PROTECTION_WINDOW":120}}"""),
            Row(tenant, other.SiteId, null));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var before = await reader.ReadAsync([first, other], "CAR", point.AddMinutes(-1), null, default);
        Assert.All(before, result => Assert.Equal(1, result.Calculation?.GenerallyAvailableCount));
        var at = await reader.ReadAsync([first, other], "CAR", point, null, default);
        Assert.Equal(0, at[0].Calculation?.GenerallyAvailableCount);
        Assert.Equal(1, at[1].Calculation?.GenerallyAvailableCount);
        Assert.Equal(at[0].EvaluatedAt, at[1].EvaluatedAt);
        Assert.Equal(first.FacilityObservedAt, at[0].FacilityObservedAt);
        Assert.Empty(db.ChangeTracker.Entries());
        Assert.Null(db.Database.CurrentTransaction);
    }
}
