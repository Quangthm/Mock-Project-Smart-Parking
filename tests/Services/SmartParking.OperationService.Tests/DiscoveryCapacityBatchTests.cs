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
        [new(bay, ["CAR"], true, true)], true, true);

    private static ReservationDbContext Context(string? connection = null) => new(new DbContextOptionsBuilder<ReservationDbContext>()
        .UseNpgsql(connection ?? "Host=localhost;Database=unused").Options);

    [Fact]
    public async Task ProviderBindsExactPairsAndBoundedFactFamiliesWithoutOpeningConnection()
    {
        await using var db = Context();
        var other = Scope() with { TenantId = Guid.NewGuid(), SiteId = Guid.NewGuid() };
        DiscoveryCapacityScope[] scopes = [Scope(), other];
        var query = new DiscoveryFactBatchQuery(db, scopes, At, [At.AddHours(1), At.AddHours(2)]);
        var future = new AvailabilityTarget(AvailabilityEvaluationPurpose.FuturePoint, "CAR", At, At.AddHours(1), TimeSpan.FromHours(2));
        var expires = future with { OccupancyValidity = TimeSpan.FromHours(1) };
        var selected = DiscoveryCapacityBatchReader.AdmissionOwnerSites([(scopes[0], future), (other, expires)]);
        using var bookings = query.Bookings(At, selected).CreateDbCommand();
        Assert.Equal(new[] { other.SiteId }, DiscoveryCapacityBatchReader.AdmissionOwnerSites(
            [(scopes[0], expires), (other, future with { OccupancyValidity = null })]));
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
        Assert.Equal(7, bookings.Parameters.Count);
        Assert.Equal(5, sessions.Parameters.Count);
        Assert.Equal(5, pins.Parameters.Count);
        Assert.Equal(6, quotas.Parameters.Count);
        Assert.Contains("a.tenant_id = scope.tenant AND a.site_id = scope.site AND a.reservation_id = f.id", bookings.CommandText);
        Assert.Contains("v.tenant_id = scope.tenant AND v.site_id = scope.site AND v.reservation_id = f.id", bookings.CommandText);
        Assert.Contains("v.exit_time IS NULL AND v.vehicle_type = 'CAR' AND v.current_slot_id IS NULL", bookings.CommandText);
        Assert.Contains("f.active_claim_slot_id IS NULL AND NOT EXISTS", bookings.CommandText);
        Assert.DoesNotContain("@owner_ids", bookings.CommandText);
        Assert.Equal(2, bookings.CommandText.Split("LIMIT @limit").Length);
        Assert.Equal(new[] { site }, bookings.Parameters["admission_owner_sites"].Value);
        Assert.Contains("scope.site = ANY(@admission_owner_sites)", bookings.CommandText);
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
        var evidence = DiscoveryCapacitySnapshot.ReadEvidence(bookings, default);
        var calculation = DiscoveryCapacitySnapshot.Calculate(scope, target, null, false, [], bookings, visits,
            [], evidence, new Dictionary<Guid, OperationalPolicyRow>(), default);
        return new(scope, target.EvaluatedAt, calculation);
    }

    [Theory]
    [InlineData(AvailabilityEvaluationPurpose.Current, true)]
    [InlineData(AvailabilityEvaluationPurpose.Current, false)]
    [InlineData(AvailabilityEvaluationPurpose.FuturePoint, true)]
    [InlineData(AvailabilityEvaluationPurpose.Interval, true)]
    public void VisibleOccupationFollowsAuthorizedViewAcrossModes(AvailabilityEvaluationPurpose purpose, bool occupied)
    {
        var stock = Enumerable.Range(0, 5).Select(_ => new NamedCapacityResource(Guid.NewGuid(), ["CAR"], true, true)).ToArray();
        var scope = Scope() with { Resources = stock };
        var motorcycle = new DiscoveryVisibleResource(Guid.NewGuid(), "MOTORCYCLE", false, false);
        DiscoveryVisibleResource[] all = [.. stock.Select(r => new DiscoveryVisibleResource(r.SlotId, "CAR", true, false)), motorcycle];
        // An explicit future point equal to the DB instant must retain future-point W semantics.
        var point = purpose == AvailabilityEvaluationPurpose.Interval ? At.AddHours(1) : At;
        var stay = purpose == AvailabilityEvaluationPurpose.Interval ? new ReservationInterval(point, point.AddHours(1)) : null;
        var target = new AvailabilityTarget(purpose, "CAR", At, point, TimeSpan.FromHours(4), stay, stay, stay is null ? null : true);
        ParkingSessionRow[] visits = occupied ? [new() { Id = Guid.NewGuid(), TenantId = tenant, SiteId = site,
            CurrentSlotId = motorcycle.SlotId, EntryTime = At.AddMinutes(-1), VehicleType = "MOTORCYCLE", SessionStatus = "ACTIVE" }] : [];
        ReservationRow[] bookings = stay is null ? [] : [new() { Id = Guid.NewGuid(), TenantId = tenant, SiteId = site,
            TargetSlotId = stock[0].SlotId, VehicleType = "CAR", Status = "CONFIRMED", ExpectedStartTime = point.AddMinutes(30),
            ExpectedEndTime = stay.End, AcceptedOperationalPolicySnapshot = """{"Values":{"RESERVATION_PROTECTION_WINDOW":0}}""" }];

        var baseline = Assert.IsType<AvailabilityCalculation>(EvaluateScope(scope, target, visits, bookings).Calculation);
        Assert.Empty(baseline.OccupationObservations);
        Assert.Equal(stock.Select(r => r.SlotId), baseline.Resources.Select(r => r.SlotId));
        Assert.Equal(AvailabilityMeasure.Known(5), baseline.G);
        Assert.Equal(purpose switch
        {
            AvailabilityEvaluationPurpose.Current => AvailabilityMeasure.Known(5),
            AvailabilityEvaluationPurpose.FuturePoint => AvailabilityMeasure.Known(5),
            _ => AvailabilityMeasure.Inapplicable
        }, baseline.W);
        Assert.Equal(stay is null ? AvailabilityMeasure.Inapplicable : AvailabilityMeasure.Known(4), baseline.B);

        void CheckView(bool complete, params DiscoveryVisibleResource[] members)
        {
            var view = Manifest(scope, members) with { Complete = complete, RequestedStay = stay,
                TargetAt = purpose == AvailabilityEvaluationPurpose.Current ? null : point };
            var result = EvaluateScope(scope with { VisibleInventory = view }, target, visits, bookings);
            var calculation = Assert.IsType<AvailabilityCalculation>(result.Calculation);
            Assert.Equal(complete, result.VisibleInventoryComplete);
            Assert.Equal(baseline.Target, calculation.Target);
            Assert.Equal(baseline.InventoryComplete, calculation.InventoryComplete);
            Assert.Equal(baseline.Resources.ToArray(), calculation.Resources.ToArray());
            Assert.Equal((baseline.G, baseline.W, baseline.B), (calculation.G, calculation.W, calculation.B));
            Assert.Equal(members.Select(m => new ResourceOccupationObservation(m.SlotId,
                occupied && m.SlotId == motorcycle.SlotId, occupied && m.SlotId == motorcycle.SlotId)),
                calculation.OccupationObservations);
        }
        CheckView(true, all);
        CheckView(true, all[0]);
        CheckView(true, motorcycle);
        CheckView(true);
        CheckView(false, all[1], motorcycle);
    }

    [Fact]
    public void AvE2dExpiredOccupationAcrossVisiblePopulations()
    {
        var restricted = new NamedCapacityResource(Guid.NewGuid(), ["CAR"], false, false);
        var backup = new NamedCapacityResource(Guid.NewGuid(), ["CAR"], true, true, FixedBackup: true);
        var scope = Scope() with { Resources = [Scope().Resources.Single(), restricted, backup] };
        var bike = new DiscoveryVisibleResource(Guid.NewGuid(), "MOTORCYCLE", true, false);
        DiscoveryVisibleResource[] full = [.. scope.Resources.Select(r =>
            new DiscoveryVisibleResource(r.SlotId, "CAR", r.EligibleAtPoint, r.FixedBackup)), bike];
        var visits = full.Select(r => new ParkingSessionRow { Id = Guid.NewGuid(), TenantId = tenant, SiteId = site,
            EntryTime = At, SessionStatus = "ACTIVE", CurrentSlotId = r.SlotId, VehicleType = r.VehicleType! }).ToArray();
        var point = At.AddHours(2);
        var target = new AvailabilityTarget(AvailabilityEvaluationPurpose.FuturePoint, "CAR", At, point, TimeSpan.FromHours(1));
        using var db = Context();
        var baseline = EvaluateScope(scope, target, visits).Calculation!;
        Assert.Equal((1, 1), (baseline.G.Exact, baseline.W.Exact));
        Assert.Empty(baseline.OccupationObservations);
        var query = new DiscoveryFactBatchQuery(db, [scope], point, [point]);
        using var original = query.Bookings(At, []).CreateDbCommand();
        foreach (DiscoveryVisibleResource[] visible in new DiscoveryVisibleResource[][] { [], full, [full[0], full[1]], [bike] })
        {
            var selected = scope with { VisibleInventory = Manifest(scope, visible) with { TargetAt = point } };
            var calc = EvaluateScope(selected, target, visits).Calculation!;
            Assert.Equal((baseline.G, baseline.W), (calc.G, calc.W));
            Assert.Equal(baseline.Resources.ToArray(), calc.Resources.ToArray());
            Assert.Equal(visible.Select(r => new ResourceOccupationObservation(r.SlotId, true, false)), calc.OccupationObservations);
            using var cmd = new DiscoveryFactBatchQuery(db, [selected], point, [point]).Bookings(At, []).CreateDbCommand();
            Assert.Equal(original.CommandText, cmd.CommandText);
            Assert.Equal(original.Parameters.Count, cmd.Parameters.Count);
        }
    }

    [Fact]
    public void VisibleOccupationPreservesRestrictedBackupAndCrossCategoryPhysicalFacts()
    {
        var ordinary = Enumerable.Range(0, 5).Select(_ => new NamedCapacityResource(Guid.NewGuid(), ["CAR"], true, true)).ToArray();
        var restricted = new NamedCapacityResource(Guid.NewGuid(), ["CAR"], false, false);
        var backup = new NamedCapacityResource(Guid.NewGuid(), ["CAR"], true, true, FixedBackup: true);
        var scope = Scope() with { Resources = [.. ordinary, restricted, backup] };
        scope = scope with { VisibleInventory = Manifest(scope, [.. scope.Resources.Select(r =>
            new DiscoveryVisibleResource(r.SlotId, "CAR", r.EligibleAtPoint, r.FixedBackup))]) };
        var target = new AvailabilityTarget(AvailabilityEvaluationPurpose.Current, "CAR", At, At, null);
        ParkingSessionRow Visit(Guid slot, string category) => new() { Id = Guid.NewGuid(), TenantId = tenant, SiteId = site,
            CurrentSlotId = slot, EntryTime = At, VehicleType = category, SessionStatus = "ACTIVE" };
        ParkingSessionRow[] visits = [Visit(restricted.SlotId, "CAR"), Visit(backup.SlotId, "CAR")];
        var calculation = EvaluateScope(scope, target, visits).Calculation!;
        Assert.Equal(7, calculation.Resources.Count);
        Assert.Equal((5, 5), (calculation.G.Exact, calculation.W.Exact));
        foreach (var resource in new[] { restricted, backup })
        {
            var row = calculation.Resources.Single(r => r.SlotId == resource.SlotId);
            Assert.False(row.GenerallyAvailable);
            Assert.True(row.ActuallyOccupied);
            Assert.Contains(new ResourceOccupationObservation(resource.SlotId, true, true), calculation.OccupationObservations);
        }
        var conflict = EvaluateScope(scope, target, [.. visits, Visit(ordinary[0].SlotId, "MOTORCYCLE")]).Calculation!;
        Assert.Equal((4, 4), (conflict.G.Exact, conflict.W.Exact));
        Assert.Contains(new ResourceOccupationObservation(ordinary[0].SlotId, true, true), conflict.OccupationObservations);
    }

    [Theory]
    [InlineData("current")]
    [InlineData("point")]
    [InlineData("interval")]
    public void VisibleCarModelPreservesOrdinaryRowsAndSiteTotals(string mode)
    {
        var ordinary = Enumerable.Range(0, 5).Select(_ => new NamedCapacityResource(Guid.NewGuid(), ["CAR"], true, true)).ToArray();
        var first = ordinary[0].SlotId;
        var scope = Scope() with { Resources = ordinary, PointStockComplete = mode != "interval" };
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
            Assert.Equal(mode == "interval" ? AvailabilityMeasure.Inapplicable : AvailabilityMeasure.Known(5), calculation.W);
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
        var incomplete = EvaluateScope(scope with { VisibleInventory = manifest, PointStockComplete = false, StayStockComplete = false }, target, [occupant], booking);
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
        var scope = Scope();
        var ordinary = new DiscoveryVisibleResource(bay, "CAR", true, false);
        var inactive = new DiscoveryVisibleResource(Guid.NewGuid(), "CAR", false, false);
        var unknown = new DiscoveryVisibleResource(Guid.NewGuid(), null, null, null);
        var maintenance = new DiscoveryVisibleResource(excluded, "CAR", false, false);
        var manifest = Manifest(scope, ordinary, inactive, unknown, maintenance);
        var visits = Enumerable.Range(0, 2).Select(_ => new ParkingSessionRow { Id = Guid.NewGuid(), TenantId = tenant,
            SiteId = site, EntryTime = At.AddHours(-1), VehicleType = "CAR", SessionStatus = "ACTIVE" }).ToArray();
        Assert.Equal(-1, EvaluateScope(scope, target, visits).Calculation?.WalkInAdmissibleCount);
        scope = scope with { VisibleInventory = manifest };
        var visibleOnly = EvaluateScope(scope, target, visits);
        Assert.Equal(1, visibleOnly.Calculation?.GenerallyAvailableCount);
        Assert.Equal(-1, visibleOnly.Calculation?.WalkInAdmissibleCount);
        Assert.Equal(bay, Assert.Single(visibleOnly.Calculation!.Resources).SlotId);
        Assert.False(inactive.Eligible);
        Assert.Null(unknown.Eligible);
        var knownIds = manifest.Resources.Select(r => r.SlotId).ToHashSet();
        Assert.Contains(excluded, knownIds);
        var unregistered = Guid.NewGuid();
        Assert.DoesNotContain(unregistered, knownIds);
        Assert.DoesNotContain(visibleOnly.Calculation.Resources, r => r.SlotId == unregistered);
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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void VisibleOccupationCannotTurnAHeldOrForeignSnapshotIntoACalculation(bool held)
    {
        var scope = Scope();
        scope = scope with { VisibleInventory = Manifest(scope, new DiscoveryVisibleResource(bay, "CAR", true, false)) };
        DiscoveryCapacityBatchReader.ValidateScopes([scope], "CAR", null, null, default);
        var visit = new ParkingSessionRow { Id = Guid.NewGuid(), TenantId = held ? tenant : Guid.NewGuid(), SiteId = site,
            CurrentSlotId = bay, EntryTime = At, VehicleType = "CAR", SessionStatus = "ACTIVE" };
        var target = new AvailabilityTarget(AvailabilityEvaluationPurpose.Current, "CAR", At, At, null);
        Assert.Null(DiscoveryCapacitySnapshot.Calculate(scope, target, null, held, [], [], [visit], [],
            null, new Dictionary<Guid, OperationalPolicyRow>(), default));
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
        // A later two-hour site value cannot replace an earlier four-hour acceptance.
        var currentSite = new OperationalPolicyRow { Id = Guid.NewGuid(), TenantId = tenant, SiteId = site,
            Version = 3, ReservationProtectionWindowHours = 2 };
        Assert.Equal(TimeSpan.FromHours(2), DiscoveryCapacityPolicies.Duration(platform, currentSite, "RESERVATION_PROTECTION_WINDOW"));
        var target = new AvailabilityTarget(AvailabilityEvaluationPurpose.Current, "CAR", At, At, null);
        var future = new ReservationRow { Id = Guid.NewGuid(), TenantId = tenant, SiteId = site, TargetSlotId = bay,
            VehicleType = "CAR", Status = "CONFIRMED", CreatedAt = booking.CreatedAt, ExpectedStartTime = At.AddHours(3),
            ExpectedEndTime = At.AddHours(4), AcceptedOperationalPolicySnapshot = json };
        AvailabilityCalculation CountAt(DateTimeOffset instant) => DiscoveryCapacitySnapshot.Calculate(Scope(),
            target with { EvaluatedAt = instant, TargetAt = instant }, null, false, [], [future], [], [],
            DiscoveryCapacitySnapshot.ReadEvidence([future], default), history, default)!;
        Assert.Equal(0, CountAt(At).G.Exact);
        future.AcceptedOperationalPolicySnapshot = """{"Values":{"RESERVATION_PROTECTION_WINDOW":120}}""";
        Assert.Equal(1, CountAt(At).G.Exact);
        Assert.Equal(0, CountAt(At.AddHours(1)).G.Exact);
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
        Assert.Null(Read(scope with { PointStockComplete = false, StayStockComplete = false }, [])?.GenerallyAvailableCount);
        Assert.Null(Read(scope, [], held: true));
        Assert.Null(Read(scope, [], new() { TenantId = Guid.NewGuid(), SiteId = site, Active = true }));
        Assert.Equal(0, Read(scope, [], new() { TenantId = tenant, SiteId = site, Active = false })?.GenerallyAvailableCount);
        var visit = new ParkingSessionRow { Id = Guid.NewGuid(), EntryTime = At.AddMinutes(-1), CurrentSlotId = bay,
            SiteId = site, TenantId = tenant, VehicleType = "MOTORCYCLE" };
        Assert.Equal(0, Read(scope, [visit])?.GenerallyAvailableCount);
        Assert.Equal(AvailabilityMeasure.Unknown, Read(scope, Enumerable.Repeat(visit, 2049).ToArray())!.G);
        visit.TenantId = Guid.NewGuid();
        Assert.Null(Read(scope, [visit]));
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
        Assert.Equal(AvailabilityMeasure.Unknown, Read(scope, visitor, visitor)!.W);
        var excludedBay = Guid.NewGuid();
        var located = new ParkingSessionRow { Id = Guid.NewGuid(), EntryTime = At.AddMinutes(-3),
            TenantId = tenant, SiteId = site, VehicleType = "CAR", CurrentSlotId = excludedBay, SessionStatus = "ACTIVE" };
        Assert.Equal(0, Read(scope, visitor, located)?.WalkInAdmissibleCount);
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

    private AvailabilityCalculation Snapshot(AvailabilityTarget target, ReservationRow[] bookings, ParkingSessionRow[]? visits,
        SlotAllocationRow[]? pins, ReservationQuotaConfig[]? quotas, DiscoveryCapacityScope? scope = null) =>
        Assert.IsType<AvailabilityCalculation>(DiscoveryCapacitySnapshot.Calculate(scope ?? Scope(), target, null, false,
            quotas, bookings, visits, pins, DiscoveryCapacitySnapshot.ReadEvidence(bookings, default),
            new Dictionary<Guid, OperationalPolicyRow>(), default));

    [Fact]
    public void SessionOverflowPreservesProvenNamedProtectionAndWholeStayBlockers()
    {
        var at = new DateTimeOffset(2026, 11, 29, 8, 0, 0, TimeSpan.Zero);
        var current = new AvailabilityTarget(AvailabilityEvaluationPurpose.Current, "CAR", at, at, null);
        var claim = new ReservationRow { Id = Guid.NewGuid(), TenantId = tenant, SiteId = site, TargetSlotId = bay,
            VehicleType = "CAR", Status = "CONFIRMED", ExpectedStartTime = at.AddHours(1), ExpectedEndTime = at.AddHours(3),
            AcceptedOperationalPolicySnapshot = """{"Values":{"RESERVATION_PROTECTION_WINDOW":120}}""" };
        var overflow = Enumerable.Range(0, 2049).Select(_ => new ParkingSessionRow { Id = Guid.NewGuid(),
            TenantId = tenant, SiteId = site, EntryTime = at, VehicleType = "CAR", SessionStatus = "ACTIVE" }).ToArray();
        AvailabilityTarget Interval(int start, int end)
        {
            var stay = new ReservationInterval(at.AddHours(start), at.AddHours(end));
            return new(AvailabilityEvaluationPurpose.Interval, "CAR", at, stay.Start, null, stay, stay, true);
        }
        foreach (var unavailable in new ParkingSessionRow[]?[] { null, overflow })
        {
            var read = Snapshot(current, [claim], unavailable, [], null);
            Assert.Null(read.Resources.Single().ActuallyOccupied);
            Assert.True(read.Resources.Single().AdvanceProtection);
            Assert.Equal(0, read.G.Exact);
            Assert.Equal(AvailabilityMeasure.Unknown, read.W);
            Assert.Equal(0, Snapshot(Interval(1, 2), [claim], unavailable, [], []).B.Exact);
            Assert.Equal(0, Snapshot(Interval(0, 2), [claim], unavailable, [], []).B.Exact);
            Assert.Equal(AvailabilityMeasure.Unknown, Snapshot(Interval(3, 4), [claim], unavailable, [], []).B);
            Assert.Equal(AvailabilityMeasure.Unknown, Snapshot(current, [claim], unavailable, null, null).G);
        }
        Assert.Null(DiscoveryCapacitySnapshot.ReadEvidence(Enumerable.Repeat(claim, 2049).ToArray(), default));
        Assert.Null(DiscoveryCapacitySnapshot.ReadEvidence([claim, claim], default));
        Assert.Equal(1, Snapshot(current, [], [], [], null, Scope() with { SiteId = Guid.NewGuid() }).W.Exact);
    }

    [Fact]
    public void OnlyAProvenOwnerResolvesAnActivePinAttachedToALocatedSession()
    {
        var at = new AvailabilityTarget(AvailabilityEvaluationPurpose.Current, "CAR", At, At, null);
        var owner = Guid.NewGuid();
        var visit = new ParkingSessionRow { Id = Guid.NewGuid(), TenantId = tenant, SiteId = site,
            EntryTime = At.AddHours(-1), CurrentSlotId = bay, LocationScannedAt = At.AddMinutes(-20),
            ReservationId = owner, VehicleType = "CAR", SessionStatus = "ACTIVE" };
        var pin = new SlotAllocationRow { Id = Guid.NewGuid(), SlotId = bay, TenantId = tenant, SiteId = site,
            ReservationId = owner, ParkingSessionId = visit.Id, AllocationStatus = "OCCUPIED",
            AllocatedStartTime = At.AddHours(-1), AllocatedEndTime = At.AddHours(1) };
        var orphan = Snapshot(at, [], [visit], [pin], null);
        Assert.True(orphan.Resources.Single().ActuallyOccupied);
        Assert.Equal(0, orphan.G.Exact);
        Assert.Equal(AvailabilityMeasure.AtLeast(-1), orphan.W);
        var released = new ReservationRow { Id = owner, TenantId = tenant, SiteId = site, TargetSlotId = bay,
            VehicleType = "CAR", Status = "CANCELLED", ExpectedStartTime = At.AddHours(-1), ExpectedEndTime = At };
        pin.AllocatedEndTime = At;
        var ended = Snapshot(at, [released], [visit], [pin], null);
        Assert.True(ended.Resources.Single().ActuallyOccupied);
        Assert.False(ended.Resources.Single().AdvanceProtection);
        Assert.Equal(0, ended.W.Exact);
    }

    [Fact]
    public void IndependentStockCertificatesBindVisibleEligibilityToOriginalStay()
    {
        var stay = new ReservationInterval(At, At.AddHours(1));
        var target = new AvailabilityTarget(AvailabilityEvaluationPurpose.Interval, "CAR", At, At, null, stay, stay, true);
        var other = Guid.NewGuid();
        var scope = Scope() with { Resources = [new(bay, ["CAR"], true, true), new(other, ["CAR"], true, false)] };
        scope = scope with { VisibleInventory = Manifest(scope, new DiscoveryVisibleResource(other, "CAR", false, false))
            with { TargetAt = At, RequestedStay = stay } };
        DiscoveryCapacityBatchReader.ValidateScopes([scope], "CAR", At, stay, default);
        Assert.Equal(2, Snapshot(target, [], [], [], [], scope).G.Exact);
        Assert.Equal(1, Snapshot(target, [], [], [], [], scope).B.Exact);
        var legacy = scope with { Resources = [scope.Resources.First()], PointStockComplete = false };
        var partial = Snapshot(target, [], [], [], [], legacy);
        Assert.Equal(AvailabilityMeasure.AtLeast(1), partial.G);
        Assert.Equal(1, partial.B.Exact);
        Assert.Equal(0, Snapshot(target, [], [], [], [], scope with { Resources = [] }).B.Exact);
        var missing = scope with { Resources = [], PointStockComplete = false, StayStockComplete = false };
        Assert.Equal(AvailabilityMeasure.Unknown, Snapshot(target, [], [], [], [], missing).G);
        Assert.Equal(AvailabilityMeasure.Unknown, Snapshot(target, [], [], [], [], missing).B);
    }

    [Fact]
    public void PointOnlyHorizonPreservesIndependentZerosAndCannotProvePositiveBookability()
    {
        var stay = new ReservationInterval(At.AddHours(1), At.AddHours(2));
        var target = new AvailabilityTarget(AvailabilityEvaluationPurpose.Interval, "CAR", At, stay.Start, null, stay);
        var quota = new ReservationQuotaConfig { Id = Guid.NewGuid(), TenantId = tenant, SiteId = site,
            VehicleType = "CAR", IsActive = true, MaxReservationQuota = 0 };
        var open = Snapshot(target, [], [], [], []);
        Assert.Equal(1, open.G.Exact);
        Assert.Null(open.Resources.Single().IntervalCompatible);
        Assert.Equal(AvailabilityMeasure.Unknown, open.B);
        Assert.Equal(0, Snapshot(target, [], null, null, [quota]).B.Exact);
        var closed = Scope() with { Resources = [new(bay, ["CAR"], false, false)] };
        Assert.Equal(0, Snapshot(target, [], null, null, null, closed).B.Exact);
        var claim = new ReservationRow { Id = Guid.NewGuid(), TenantId = tenant, SiteId = site, TargetSlotId = bay,
            VehicleType = "CAR", Status = "CONFIRMED", ExpectedStartTime = stay.Start, ExpectedEndTime = stay.End };
        Assert.Equal(0, Snapshot(target, [claim], null, [], []).B.Exact);
        var allowed = target with { EffectiveStay = stay, BookingWindowAllowed = true };
        Assert.Equal(1, Snapshot(allowed, [], [], [], []).B.Exact);
        var positive = new ReservationQuotaConfig { Id = Guid.NewGuid(), TenantId = tenant, SiteId = site,
            VehicleType = "CAR", IsActive = true, MaxReservationQuota = 1 };
        claim.TargetSlotId = Guid.NewGuid();
        Assert.Equal(0, Snapshot(allowed, [claim], [], [], [positive]).B.Exact);
        Assert.Equal(1, Snapshot(allowed, [claim], [], [], []).B.Exact);
        Assert.Equal(AvailabilityMeasure.Unknown, Snapshot(allowed, [], [], [], null).B);
        Assert.Equal(AvailabilityMeasure.Unknown, Snapshot(allowed, [], [], [], [quota, quota]).B);
        quota.MaxReservationQuota = -1;
        Assert.Equal(AvailabilityMeasure.Unknown, Snapshot(allowed, [], [], [], [quota]).B);
    }

    [Fact]
    public void ConfiguredProjectionAndBufferChangeTheApplicableBoundaries()
    {
        var platform = new OperationalPolicyRow { Id = Guid.NewGuid(), Version = 1, MinReservationDurationMinutes = 10,
            MaxReservationDurationHours = 5, MaxAdvanceBookingDays = 2, InterBookingBufferMinutes = 15,
            OccupancyValidityTimespanHours = 1 };
        var local = new OperationalPolicyRow { Id = Guid.NewGuid(), Version = 1, TenantId = tenant, SiteId = site };
        var point = At.AddHours(1);
        var visit = new ParkingSessionRow { Id = Guid.NewGuid(), TenantId = tenant, SiteId = site,
            EntryTime = At.AddMinutes(-1), CurrentSlotId = bay, VehicleType = "CAR", SessionStatus = "ACTIVE" };
        AvailabilityTarget Forecast() => new(AvailabilityEvaluationPurpose.FuturePoint, "CAR", At, point,
            DiscoveryCapacityPolicies.Duration(platform, local, DiscoveryCapacityPolicies.Projection));
        Assert.False(Snapshot(Forecast(), [], [visit], [], null).Resources.Single().OccupiedAtTarget);
        platform.OccupancyValidityTimespanHours = 2;
        Assert.True(Snapshot(Forecast(), [], [visit], [], null).Resources.Single().OccupiedAtTarget);
        var stay = new ReservationInterval(point, point.AddHours(1));
        var claim = new ReservationRow { Id = Guid.NewGuid(), TenantId = tenant, SiteId = site, VehicleType = "CAR",
            TargetSlotId = bay, Status = "CONFIRMED", ExpectedStartTime = stay.End.AddMinutes(14), ExpectedEndTime = stay.End.AddHours(1) };
        AvailabilityCalculation Book()
        {
            var effective = DiscoveryCapacityPolicies.EffectiveStay(stay, At, platform, local, out var allowed);
            return Snapshot(new(AvailabilityEvaluationPurpose.Interval, "CAR", At, point, null, stay, effective, allowed),
                [claim], [], [], []);
        }
        Assert.Equal(0, Book().B.Exact);
        platform.InterBookingBufferMinutes = 0;
        Assert.Equal(1, Book().B.Exact);
        claim.Status = "PENDING_PAYMENT";
        claim.ExpectedStartTime = stay.Start;
        claim.CreatedAt = At.AddMinutes(-15);
        claim.HoldExpiresAt = At.AddMinutes(2);
        platform.PaymentHoldDurationMinutes = 1;
        Assert.Equal(0, Book().B.Exact);
        var expired = new AvailabilityTarget(AvailabilityEvaluationPurpose.Interval, "CAR", claim.HoldExpiresAt.Value,
            point, null, stay, stay, true);
        Assert.Equal(1, Snapshot(expired, [claim], [], [], []).B.Exact);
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
        Assert.Equal(tail.Id, pin.ReservationId);
        var bookings = await query.Bookings(at, [site]).ToArrayAsync();
        Assert.True(new HashSet<Guid> { live.Id, missingH.Id, uncertain.Id, tail.Id }.SetEquals(bookings.Select(r => r.Id)));
        var admission = new ParkingSessionRow { Id = Guid.NewGuid(), TenantId = tenant, SiteId = site,
            VehicleType = "CAR", SessionStatus = "ACTIVE", ReservationId = cancelled.Id, EntryTime = at.AddMinutes(-1) };
        db.Add(admission);
        await db.SaveChangesAsync();
        Assert.Contains(await query.Bookings(at, [site]).ToArrayAsync(), r => r.Id == cancelled.Id);
        Assert.DoesNotContain(await query.Bookings(at, []).ToArrayAsync(), r => r.Id == cancelled.Id);
        allocation.ReservationId = cancelled.Id;
        db.Update(allocation);
        await db.SaveChangesAsync();
        Assert.DoesNotContain(await query.Bookings(at, [site]).ToArrayAsync(), r => r.Id == cancelled.Id);
        var after = new DiscoveryFactBatchQuery(db, [Scope()], allocation.AllocatedEndTime, [allocation.AllocatedEndTime]);
        Assert.Empty(await after.Allocations().ToArrayAsync());
        Assert.Contains(await after.Bookings(at, [site]).ToArrayAsync(), r => r.Id == cancelled.Id);
        db.ChangeTracker.Clear();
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
        Assert.Equal(0, after[0].Calculation?.GenerallyAvailableCount);
        Assert.Equal(1, after[1].Calculation?.GenerallyAvailableCount);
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
