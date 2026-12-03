using SmartParking.OperationService.Application.Discovery;
using SmartParking.OperationService.Application.Reservations;
using SmartParking.OperationService.Domain.Entities;
using SmartParking.OperationService.Domain.Reservations;
using SmartParking.OperationService.Persistence.Repositories;

namespace SmartParking.OperationService.Tests;

public sealed class CertifiedAvailabilityProofTests
{
    private static DateTimeOffset At(int hour, int minute = 0) => new(2026, 11, 30, hour, minute, 0, TimeSpan.Zero);
    private static NamedCapacityResource Bay() => new(Guid.NewGuid(), ["CAR"], true, true);
    private static AvailabilityTarget Current => new(AvailabilityEvaluationPurpose.Current, "CAR", At(8), At(8), TimeSpan.Zero);
    private static AvailabilityTarget Interval(int start = 9, int end = 11, int buffer = 0) =>
        new(AvailabilityEvaluationPurpose.Interval, "CAR", At(8), At(start), TimeSpan.Zero,
            new(At(start), At(end)), new(At(start), At(end).AddMinutes(buffer)), true);
    private static CapacityVisit Visit(Guid? slot = null, Guid? owner = null) =>
        new(Guid.NewGuid(), owner, slot, At(7));
    private static AvailabilityCalculation Read(AvailabilityTarget target, NamedCapacityResource[] stock,
        CapacityDemand[]? bookings = null, CapacityVisit[]? visits = null, CapacityAllocation[]? pins = null,
        int? quota = null, AvailabilityCoverage coverage = AvailabilityCoverage.Complete) =>
        ReservationAvailability.Calculate(target, stock, bookings ?? [], visits ?? [], pins ?? [], quota, coverage, default);

    // Concrete answers are specified by each fixture, independently of the evaluator.
    private static void Minimum(AvailabilityMeasure measure, int expected, params int[] legalAnswers)
    {
        Assert.Equal(AvailabilityQuality.LowerBound, measure.Quality);
        Assert.Null(measure.Exact);
        Assert.Equal(expected, measure.Minimum);
        Assert.NotEmpty(legalAnswers);
        Assert.All(legalAnswers, answer => Assert.True(expected <= answer));
    }

    [Fact]
    public void PartialCoveragePreservesNamedAdvanceProtection()
    {
        var bay = Bay();
        var claim = new CapacityDemand(Guid.NewGuid(), bay.SlotId, At(9), At(11), AcceptedProtection: TimeSpan.FromHours(2));
        var result = Read(Current, [bay], [claim], coverage: AvailabilityCoverage.Complete & ~AvailabilityCoverage.Visits);
        var row = Assert.Single(result.Resources);
        Assert.Equal((true, false, AvailabilityMeasure.Known(0)), (row.AdvanceProtection, row.GenerallyAvailable, result.G));
        Assert.Null(row.ActuallyOccupied);
        Assert.Null(row.OccupiedAtTarget);
        Assert.Equal(AvailabilityMeasure.Unknown, result.W);
    }

    [Fact]
    public void PartialCoveragePreservesNamedCommercialOverlap()
    {
        var bay = Bay();
        var claim = new CapacityDemand(Guid.NewGuid(), bay.SlotId, At(9), At(11), AcceptedProtection: TimeSpan.FromHours(2));
        var coverage = AvailabilityCoverage.Complete & ~AvailabilityCoverage.Visits;
        var result = Read(Interval(), [bay], [claim], coverage: coverage);
        var row = Assert.Single(result.Resources);
        Assert.Equal((true, false, AvailabilityMeasure.Known(0)), (row.CommercialCommitment, row.IntervalCompatible, result.B));
        Assert.Null(row.ActuallyOccupied);
        // A claim beginning mid-stay also rules out the bay. An adjacent stay has no proven blocker.
        Assert.Equal(AvailabilityMeasure.Known(0), Read(Interval(8, 10), [bay], [claim], coverage: coverage).B);
        Assert.Equal(AvailabilityMeasure.Unknown, Read(Interval(8, 9), [bay], [claim], coverage: coverage).B);
    }

    [Theory]
    [InlineData(AvailabilityCoverage.Allocations)]
    [InlineData(AvailabilityCoverage.Visits)]
    public void PartialCoverageRequiresEvidenceForTheEffectiveBay(AvailabilityCoverage missing)
    {
        var original = Bay();
        var replacement = Bay();
        var booking = new CapacityDemand(Guid.NewGuid(), null, At(9), At(11), TargetSlot: original.SlotId,
            AcceptedProtection: TimeSpan.FromHours(2));
        var visit = Visit(replacement.SlotId, booking.Id);
        var pin = new CapacityAllocation(replacement.SlotId, At(8), At(11), "OCCUPIED", booking.Id, visit.Id, At(8));
        var reassigned = booking with { Allocations = [pin] };
        var coverage = AvailabilityCoverage.Complete & ~missing;
        NamedCapacityResource[] stock = [original, replacement];
        var current = Read(Current, stock, [reassigned], [visit], coverage: coverage);
        var interval = Read(Interval(), stock, [reassigned], [visit], coverage: coverage);
        Assert.Equal(AvailabilityMeasure.Unknown, current.G);
        Assert.Equal(AvailabilityMeasure.Unknown, interval.B);
        Assert.All(current.Resources, row => Assert.Null(row.AdvanceProtection));
        Assert.All(interval.Resources, row =>
        {
            Assert.Null(row.CommercialCommitment);
            Assert.Null(row.IntervalCompatible);
        });
        if (missing == AvailabilityCoverage.Allocations)
        {
            Assert.True(current.Resources[1].ActuallyOccupied);
            Assert.False(current.Resources[1].GenerallyAvailable);
            Assert.Equal(AvailabilityMeasure.Known(0), Read(Current, [replacement], [reassigned], [visit], coverage: coverage).G);
        }
        var restricted = original with { EligibleAtPoint = false, EligibleThroughoutRequestedStay = false };
        Assert.Equal(AvailabilityMeasure.Known(0), Read(Interval(), [restricted], [reassigned], [visit], coverage: coverage).B);

        // A corroborated reassignment releases the original bay only for its effective interval.
        Assert.Equal(1, Read(Interval(), [original], [reassigned], [visit]).B.Exact);
        Assert.Equal(0, Read(Interval(), [original], [booking]).B.Exact);
    }

    [Fact]
    public void PartialCoverageRequiresAnIndependentWitnessForEachReservation()
    {
        var bay = Bay();
        var named = new CapacityDemand(Guid.NewGuid(), bay.SlotId, At(9), At(11), AcceptedProtection: TimeSpan.FromHours(2));
        var unnamed = named with { Id = Guid.NewGuid(), Slot = null };
        var pin = new CapacityAllocation(bay.SlotId, At(8), At(11), "OCCUPIED", unnamed.Id, Guid.NewGuid(), At(8));
        var disputed = unnamed with { Allocations = [pin] };
        var coverage = AvailabilityCoverage.Complete & ~AvailabilityCoverage.Visits;

        var point = Read(Current, [bay], [disputed], coverage: coverage);
        var stay = Read(Interval(), [bay], [disputed], coverage: coverage);
        Assert.Null(point.Resources[0].AdvanceProtection);
        Assert.Null(stay.Resources[0].CommercialCommitment);
        Assert.Equal(AvailabilityMeasure.Unknown, point.G);
        Assert.Equal(AvailabilityMeasure.Unknown, stay.B);

        // A different reservation independently names this bay, even while the pin is disputed.
        Assert.Equal(AvailabilityMeasure.Known(0), Read(Current, [bay], [disputed, named], coverage: coverage).G);
        Assert.Equal(AvailabilityMeasure.Known(0), Read(Interval(), [bay], [disputed, named], coverage: coverage).B);
    }


    [Fact]
    public void AvE2dBoundsAcrossLegalCompletions()
    {
        var stock = Enumerable.Range(0, 5).Select(_ => Bay()).ToArray();
        var target = Current with { Purpose = AvailabilityEvaluationPurpose.FuturePoint, TargetAt = At(9),
            OccupancyValidity = TimeSpan.FromHours(2) };
        var bay = stock[0];
        var unlocated = Visit();
        var located = Visit(bay.SlotId);
        var claim = new CapacityDemand(Guid.NewGuid(), bay.SlotId, At(10), At(11));
        foreach (var duration in new TimeSpan?[] { null, TimeSpan.FromMinutes(-1) })
        {
            var uncertain = target with { OccupancyValidity = duration };
            Assert.Equal(AvailabilityMeasure.Known(5), Read(uncertain, stock).W);
            var candidate = Read(uncertain, stock, visits: [unlocated]);
            Assert.Equal(AvailabilityMeasure.Known(5), candidate.G);
            Minimum(candidate.W, 4, 4, 5);
            foreach (var hours in new[] { 0, 2 })
            {
                var known = Read(target with { OccupancyValidity = TimeSpan.FromHours(hours) }, stock, visits: [unlocated]);
                Assert.Equal(AvailabilityMeasure.Known(hours == 0 ? 5 : 4), known.W);
            }
            var entitled = claim with { AcceptedProtection = TimeSpan.FromHours(2) };
            Assert.Equal(AvailabilityMeasure.Known(4), Read(uncertain, stock, [entitled], [Visit(owner: entitled.Id)]).W);
        }
        Minimum(Read(target, stock, [claim], [located]).W, 3, 3, 4);
        foreach (var protect in new[] { false, true })
            Assert.Equal(protect ? 3 : 4, Read(target, stock, [claim with {
                AcceptedProtection = TimeSpan.FromHours(protect ? 2 : 0) }], [located]).W.Exact);
        foreach (var admissions in new[] { 0, 1 })
        {
            var visits = admissions == 0 ? Array.Empty<CapacityVisit>() : new[] { unlocated };
            Minimum(Read(target, [bay with { EligibleAtPoint = null }], visits: visits).W,
                -admissions, -admissions, 1 - admissions);
            foreach (var eligible in new[] { false, true })
                Assert.Equal((eligible ? 1 : 0) - admissions,
                    Read(target, [bay with { EligibleAtPoint = eligible }], visits: visits).W.Exact);
        }
        Minimum(Read(target, stock, visits: [unlocated], coverage: AvailabilityCoverage.Complete & ~AvailabilityCoverage.PointStock).W,
            4, 4, 5);
        var activeClaim = claim with { Start = At(8) };
        foreach (var family in new[] { AvailabilityCoverage.Visits, AvailabilityCoverage.Admissions,
            AvailabilityCoverage.Reservations, AvailabilityCoverage.Allocations })
        {
            var partial = Read(target, stock, [activeClaim], [located], coverage: AvailabilityCoverage.Complete & ~family);
            Assert.Equal(AvailabilityMeasure.Unknown, partial.W);
            if (family == AvailabilityCoverage.Visits) Assert.True(partial.Resources[0].CommercialCommitment);
            if (family == AvailabilityCoverage.Reservations) Assert.True(partial.Resources[0].ActuallyOccupied);
        }
        Assert.Equal(AvailabilityMeasure.Unknown, Read(target, stock, visits: [unlocated, unlocated]).W);
    }

    [Fact]
    public void AvE2dProjectionBoundaryAndRollingEvaluation()
    {
        var stock = Enumerable.Range(0, 5).Select(_ => Bay()).ToArray();
        var orphan = Visit(owner: Guid.NewGuid());
        var target = Current with { Purpose = AvailabilityEvaluationPurpose.FuturePoint, TargetAt = At(9),
            OccupancyValidity = TimeSpan.FromHours(1) };
        var before = target with { TargetAt = target.TargetAt.AddTicks(-1) };
        Assert.Equal(AvailabilityMeasure.Unknown, Read(before, stock, visits: [orphan]).W);
        Assert.Equal(5, Read(target, stock, visits: [orphan]).W.Exact);
        Assert.Equal(AvailabilityMeasure.Unknown, Read(target with { EvaluatedAt = At(8, 1) }, stock, visits: [orphan]).W);
        var parked = Visit(stock[0].SlotId);
        Assert.Equal(5, Read(target, stock, visits: [parked]).W.Exact);
        var rolled = Read(target with { EvaluatedAt = At(8, 1) }, stock, visits: [parked]);
        Assert.Equal(4, rolled.W.Exact);
        Assert.True(rolled.Resources[0].ActuallyOccupied);
        var missingAdmissions = AvailabilityCoverage.Complete & ~AvailabilityCoverage.Admissions;
        Assert.Equal(5, Read(target, stock, visits: [orphan], coverage: missingAdmissions).W.Exact);
        Assert.Equal(AvailabilityMeasure.Unknown, Read(before, stock, visits: [orphan], coverage: missingAdmissions).W);
        var pin = new CapacityAllocation(stock[0].SlotId, At(8), At(10), ReservationId: orphan.ReservationId);
        Assert.Null(Read(target, stock, visits: [orphan], pins: [pin]).W.Exact);
        Assert.Equal(AvailabilityMeasure.Unknown, Read(target with { TargetAt = At(7) }, stock).W);

        // The reader consumes this very predicate when binding its array of admission-owner sites.
        Assert.True(ReservationAvailability.ProjectsOrdinaryCarDemand(before));
        Assert.False(ReservationAvailability.ProjectsOrdinaryCarDemand(target));
        Assert.True(ReservationAvailability.ProjectsOrdinaryCarDemand(Current));
        Assert.False(ReservationAvailability.ProjectsOrdinaryCarDemand(Interval()));
        Assert.Null(ReservationAvailability.ProjectsOrdinaryCarDemand(target with { OccupancyValidity = null }));
        Assert.Null(ReservationAvailability.ProjectsOrdinaryCarDemand(target with { OccupancyValidity = TimeSpan.FromTicks(-1) }));
        Assert.False(ReservationAvailability.ProjectsOrdinaryCarDemand(before with { VehicleType = "MOTORCYCLE" }));
        var saturated = target with { EvaluatedAt = DateTimeOffset.MaxValue.AddMinutes(-1), TargetAt = DateTimeOffset.MaxValue };
        Assert.False(ReservationAvailability.ProjectsOrdinaryCarDemand(saturated));
        Assert.True(ReservationAvailability.ProjectsOrdinaryCarDemand(saturated with { TargetAt = saturated.TargetAt.AddTicks(-1) }));
    }

    [Fact]
    public void PurposeSurvivesEqualityAndElapsedSelection()
    {
        var bay = Bay();
        var visit = Visit(bay.SlotId);
        var current = Read(Current, [bay], visits: [visit]);
        var future = Current with { Purpose = AvailabilityEvaluationPurpose.FuturePoint };
        var point = Read(future, [bay], visits: [visit]);
        Assert.Equal(0, current.G.Exact);
        Assert.Equal(0, current.W.Exact);
        Assert.Equal(1, point.G.Exact);
        Assert.True(point.Resources.Single().ActuallyOccupied);
        Assert.False(point.Resources.Single().OccupiedAtTarget);
        Assert.Equal(AvailabilityMeasure.Known(1), point.W);
        Assert.Equal(AvailabilityMeasure.Inapplicable, point.B);
        var elapsed = Read(future with { TargetAt = At(7) }, [bay]);
        Assert.Equal(AvailabilityMeasure.Unknown, elapsed.G);
        Assert.Equal(AvailabilityEvaluationPurpose.FuturePoint, elapsed.Target.Purpose);
        Assert.Equal(AvailabilityMeasure.Unknown, Read(Interval(7, 9), [bay]).B);
    }

    [Fact]
    public void IntervalPreservesStartEvidenceAndIndependentlyExactBookability()
    {
        var first = Bay();
        var second = Bay();
        var target = Interval();
        var missing = Read(target with { EffectiveStay = null, BookingWindowAllowed = null }, [first, second]);
        Assert.Equal(2, missing.G.Exact);
        Assert.Equal(AvailabilityMeasure.Unknown, missing.B);
        Assert.Equal(AvailabilityMeasure.Inapplicable, missing.W);
        Assert.Equal(0, Read(missing.Target, [first, second], quota: 0).B.Exact);
        Assert.Equal(0, Read(missing.Target with { BookingWindowAllowed = false }, [first]).B.Exact);
        var restrictedLater = Read(target, [first with { EligibleThroughoutRequestedStay = false }, second]);
        Assert.Equal(2, restrictedLater.G.Exact);
        Assert.Equal(1, restrictedLater.B.Exact);

        // The first segment is disputed, a later verified claim independently blocks
        // the same bay, and the second bay is free throughout. The old conjunction returned null.
        var pin = new CapacityAllocation(first.SlotId, At(9), At(10));
        var claim = new CapacityDemand(Guid.NewGuid(), first.SlotId, At(10), At(11), AcceptedProtection: TimeSpan.Zero);
        var result = Read(target, [first, second], [claim], pins: [pin]);
        Minimum(result.G, 1, 1, 2);
        Assert.Equal(AvailabilityMeasure.Known(1), result.B);
        Assert.Equal(1, result.BookableCount);
        Assert.False(result.Resources[0].IntervalCompatible);
        Assert.True(result.Resources[1].IntervalCompatible);
    }

    [Fact]
    public void MaintenanceUsesOriginalStayAndCommercialBufferEndsExclusively()
    {
        var bay = Bay();
        var target = Interval(buffer: 15);
        foreach (var maintenance in new[] { At(10, 59), At(11), At(11, 5), At(11, 15) })
        {
            var stock = bay with { EligibleThroughoutRequestedStay = maintenance >= At(11) };
            var result = Read(target, [stock]);
            Assert.Equal(1, result.G.Exact);
            Assert.Equal(maintenance == At(10, 59) ? 0 : 1, result.B.Exact);
        }
        var a = new CapacityDemand(Guid.NewGuid(), bay.SlotId, At(9), At(11, 15), AcceptedProtection: TimeSpan.Zero);
        foreach (var start in new[] { At(11, 14), At(11, 15) })
        {
            var stay = new ReservationInterval(start, At(12));
            var next = target with { TargetAt = start, RequestedStay = stay, EffectiveStay = stay };
            Assert.Equal(start == At(11, 14) ? 0 : 1, Read(next, [bay], [a]).B.Exact);
            var closed = bay with { EligibleAtPoint = false, EligibleThroughoutRequestedStay = false };
            Assert.Equal(0, Read(next, [closed], [a]).B.Exact);
            var occupied = Read(Current with { EvaluatedAt = start, TargetAt = start }, [closed], visits: [Visit(bay.SlotId)]);
            Assert.True(occupied.Resources[0].ActuallyOccupied);
            Assert.False(occupied.Resources[0].Eligible);
        }
    }

    [Fact]
    public void LiveHoldPeakQuotaAndFiniteTailsHaveDifferentBoundaries()
    {
        var a = Bay();
        var b = Bay();
        var target = Interval(buffer: 15);
        var hold = new CapacityDemand(Guid.NewGuid(), a.SlotId, At(9), At(10), Status: "PENDING_PAYMENT",
            HoldExpiresAt: At(8, 30), CreatedAt: At(7));
        var live = Read(target, [a, b], [hold]);
        Assert.Equal(2, live.G.Exact);
        Assert.Equal(1, live.B.Exact);
        Assert.Equal(2, Read(target with { EvaluatedAt = At(8, 30) }, [a, b], [hold]).B.Exact);
        var other = new CapacityDemand(Guid.NewGuid(), Guid.NewGuid(), At(11), At(11, 15));
        Assert.Equal(1, Read(target, [a, b], [other], quota: 2).B.Exact);
        Assert.Equal(2, Read(Interval(), [a, b], [other], quota: 2).B.Exact);
        var noLocation = other with { Slot = null };
        Assert.Equal(0, Read(target, [a, b], [noLocation], quota: 1).B.Exact);
        var unclearCategory = other with { Category = "" };
        Minimum(Read(target, [a, b], [unclearCategory], quota: 2).B, 1, 1, 2);

        var linked = other with { Slot = a.SlotId, Start = At(7), End = At(9) };
        var pin = new CapacityAllocation(a.SlotId, At(8), At(10), ReservationId: linked.Id);
        linked = linked with { Allocations = [pin] };
        Assert.Equal(1, Read(Interval(9, 10), [a, b], [linked], quota: 2).B.Exact);
        Assert.Equal(2, Read(Interval(10, 11), [a, b], [linked], quota: 2).B.Exact);
        var first = other with { Id = Guid.NewGuid(), Slot = a.SlotId, Start = At(9), End = At(10) };
        var second = other with { Slot = b.SlotId, Start = At(10), End = At(11) };
        Assert.Equal(0, Read(Interval(), [a, b], [first, second]).B.Exact);
    }

    [Fact]
    public void LocalBoundsHoldAcrossEverySmallCompletion()
    {
        var stock = Enumerable.Range(0, 100).Select(_ => Bay()).ToArray();
        var visits = stock.Take(19).Select(b => Visit(b.SlotId)).ToArray();
        stock[19] = stock[19] with { EligibleAtPoint = null, EligibleThroughoutRequestedStay = null };
        var baseResult = Read(Current, stock, visits: visits);
        Minimum(baseResult.G, 80, 80, 81);
        Minimum(baseResult.W, 80, 80, 81);
        var claims = stock.Take(2).Select(b => new CapacityDemand(Guid.NewGuid(), b.SlotId, At(10), At(12))).ToArray();
        CapacityVisit[] admissions = [.. visits, Visit(), Visit(), Visit()];
        var uncertain = Read(Current, stock, claims, admissions);
        var answers = new List<int>();
        foreach (var eligible in new[] { false, true })
        foreach (var protectFirst in new[] { false, true })
        foreach (var protectSecond in new[] { false, true })
        {
            var completed = stock.ToArray();
            completed[19] = completed[19] with { EligibleAtPoint = eligible };
            var concrete = Read(Current, completed, [
                claims[0] with { AcceptedProtection = TimeSpan.FromHours(protectFirst ? 2 : 0) },
                claims[1] with { AcceptedProtection = TimeSpan.FromHours(protectSecond ? 2 : 0) }], admissions);
            var g = eligible ? 81 : 80;
            int w = g - 3 - (protectFirst ? 1 : 0) - (protectSecond ? 1 : 0);
            Assert.Equal(g, concrete.G.Exact);
            Assert.Equal(w, concrete.W.Exact);
            answers.Add(w);
        }
        Minimum(uncertain.W, 75, answers.ToArray());
        var five = stock.Take(5).ToArray();
        var one = Read(Current, five, [claims[0]], [visits[0]]);
        Assert.Equal(4, one.G.Exact);
        Minimum(one.W, 3, 3, 4);
        var early = Read(Interval(8, 9), five, [claims[0]]);
        Assert.Equal(5, early.B.Exact);
        var maybe = new[] { five[0], five[1] with { EligibleThroughoutRequestedStay = null } };
        Minimum(Read(Interval(), maybe).B, 1, 1, 2);
        foreach (bool allowed in new[] { false, true })
            Assert.Equal(allowed ? 2 : 1, Read(Interval(), [maybe[0], maybe[1] with { EligibleThroughoutRequestedStay = allowed }]).B.Exact);
    }

    [Fact]
    public void ConflictingIdentitiesFenceAllPossibleBaysBeforeIndexing()
    {
        var a = Bay();
        var b = Bay();
        var c = Bay();
        var owner = new CapacityDemand(Guid.NewGuid(), a.SlotId, At(8), At(11));
        var first = new CapacityAllocation(a.SlotId, At(8), At(12), ReservationId: owner.Id);
        var second = first with { Slot = b.SlotId };
        var result = Read(Current, [a,b,c], [owner with { Allocations = [first, second] }]);
        Minimum(result.G, 1, 2);
        Assert.All(result.Resources.Take(2), row => Assert.Null(row.GenerallyAvailable));
        Assert.True(result.Resources[2].GenerallyAvailable);

        // After forecast and claim expiry the tail has a real bay and session ID,
        // but the committed session names a different owner. It cannot prove fulfillment.
        var wrongOwner = Visit(a.SlotId, Guid.NewGuid());
        var tail = first with { Status = "OCCUPIED", SessionId = wrongOwner.Id, ScannedAt = At(8) };
        var past = owner with { Start = At(7), End = At(8), Allocations = [tail] };
        var forecast = Current with { Purpose = AvailabilityEvaluationPurpose.FuturePoint, TargetAt = At(9) };
        var disputed = Read(forecast, [a, b], [past], [wrongOwner]);
        Assert.True(disputed.Resources[0].ActuallyOccupied);
        Assert.True(disputed.Resources[0].RequiresReconciliation);
        Minimum(disputed.G, 1, 1, 2);

        var inconsistent = a with { EligibleAtPoint = false, EligibleThroughoutRequestedStay = true };
        var eligibility = Read(Interval(), [inconsistent, b]);
        Minimum(eligibility.G, 1, 1, 2);
        Minimum(eligibility.B, 1, 1, 2);
        Assert.Throws<ArgumentException>(() => Read(Current, [a, a]));
        var collision = Read(Current, [a, b], visits: [Visit(a.SlotId), Visit(a.SlotId)]);
        Assert.Equal(1, collision.G.Exact);
        Minimum(collision.W, -1, 0, 1);
        Assert.Equal(AvailabilityMeasure.Unknown, Read(Current, [a, b], visits: [Visit(owner: Guid.NewGuid())]).W);

        var session = new ParkingSessionRow { Id = Guid.NewGuid(), CurrentSlotId = a.SlotId, EntryTime = At(7), VehicleType = "CAR" };
        var conflicting = new ParkingSessionRow { Id = session.Id, CurrentSlotId = b.SlotId, EntryTime = At(7), VehicleType = "CAR" };
        var facts = new ReservationAvailabilityFacts([], [session, conflicting], [], 0);
        var invalid = facts.Calculate(Interval(), [a,b], AvailabilityCoverage.Complete, default);
        Assert.Equal(AvailabilityMeasure.Unknown, invalid.G);
        Assert.Equal(0, invalid.B.Exact);
        Assert.All(invalid.Resources, row => Assert.Null(row.ActuallyOccupied));
    }

    [Fact]
    public void ExcludedAndRetiredBaysRetainActualLocationAndSeparateEntitlement()
    {
        var five = Enumerable.Range(0, 5).Select(_ => Bay()).ToArray();
        var sixth = Bay();
        var occupant = Visit(sixth.SlotId);
        foreach (var excluded in new[] { sixth with { FixedBackup = true }, sixth with { EligibleAtPoint = false } })
        {
            NamedCapacityResource[] stock = [.. five, excluded];
            var parked = Read(Current, stock, visits: [occupant]);
            Assert.Equal(5, parked.G.Exact);
            Assert.Equal(5, parked.W.Exact);
            Assert.True(parked.Resources[^1].ActuallyOccupied);
            Assert.Equal(4, Read(Current, stock, visits: [occupant, Visit()]).W.Exact);
        }
        var retained = Visit(five[0].SlotId);
        var four = five[1..];
        Assert.Equal(4, Read(Current, five, visits: [retained]).G.Exact);
        var removed = Read(Current, four, visits: [retained]);
        Assert.Equal(4, removed.G.Exact);
        Assert.Equal(4, removed.W.Exact);
        Assert.DoesNotContain(removed.Resources, row => row.SlotId == retained.Slot);
        Assert.Equal(3, Read(Current, four, visits: [retained with { Slot = four[0].SlotId }]).G.Exact);
        Assert.Equal(4, Read(Current, four).G.Exact);
        var outstanding = new CapacityDemand(Guid.NewGuid(), retained.Slot, At(9), At(10), AcceptedProtection: TimeSpan.FromHours(2));
        Minimum(Read(Current, four, [outstanding], [retained]).W, 3, 3, 4);
    }

    [Fact]
    public void AdmissionsCountOnceAcrossRepresentationMovementReleaseAndDeparture()
    {
        var five = Enumerable.Range(0, 5).Select(_ => Bay()).ToArray();
        var walkIn = Visit();
        var claim = new CapacityDemand(Guid.NewGuid(), five[0].SlotId, At(9), At(11), AcceptedProtection: TimeSpan.FromHours(2));
        var linked = Visit(owner: claim.Id);
        foreach (var (visits, g, w) in new (CapacityVisit[], int, int)[] {
            ([],5,5), ([walkIn],5,4), ([walkIn with { Slot = five[0].SlotId }],4,4),
            ([walkIn with { Slot = five[1].SlotId }],4,4), ([],5,5) })
        {
            var result = Read(Current, five, visits: visits);
            Assert.Equal(g, result.G.Exact);
            Assert.Equal(w, result.W.Exact);
        }
        Assert.Equal(4, Read(Current, five, [claim], [linked]).W.Exact);
        Assert.Equal(3, Read(Current, five, [claim], [linked, walkIn]).W.Exact);
        Assert.Equal(4, Read(Current, five, [claim with { Slot = null, Status = "CANCELLED" }], [linked]).W.Exact);
    }

    [Fact]
    public void OverflowCannotCertifyAbsenceAndZeroQuotaRemainsIndependent()
    {
        var bay = Bay();
        var site = Guid.NewGuid();
        var tenant = Guid.NewGuid();
        var scope = new DiscoveryCapacityScope(tenant, site, Guid.NewGuid(), At(8), [bay], true, true);
        Assert.Equal(ReservationAvailability.AdvisoryFactLimit + 1, DiscoveryFactBatchQuery.SentinelCount);
        var sessions = Enumerable.Range(0, 2049).Select(_ => new ParkingSessionRow { Id = Guid.NewGuid(),
            TenantId = tenant, SiteId = site, EntryTime = At(7), VehicleType = "CAR", SessionStatus = "ACTIVE" }).ToArray();
        var claims = Enumerable.Range(0, 2049).Select(_ => new ReservationRow { Id = Guid.NewGuid(), TenantId = tenant,
            SiteId = site, ExpectedStartTime = At(9), ExpectedEndTime = At(11), Status = "CANCELLED" }).ToArray();
        var evidence = claims.ToDictionary(r => r.Id, _ => AcceptedProtectionEvidence.Read(null));
        var pins = Enumerable.Range(0, 2049).Select(_ => new SlotAllocationRow { Id = Guid.NewGuid(), TenantId = tenant,
            SiteId = site, SlotId = bay.SlotId, AllocatedStartTime = At(9), AllocatedEndTime = At(10), AllocationStatus = "RESERVED" }).ToArray();
        AvailabilityCalculation? Snapshot(ReservationRow[] r, ParkingSessionRow[] s, SlotAllocationRow[] p) =>
            DiscoveryCapacitySnapshot.Calculate(scope, Current, null, false, [], r, s, p, evidence,
                new Dictionary<Guid, OperationalPolicyRow>(), default);
        Assert.Equal(1, Snapshot(claims[..2048], [], [])?.G.Exact);
        Assert.Equal(1, Snapshot([], sessions[..2048], [])?.G.Exact);
        Assert.Equal(1, Snapshot([], [], pins[..2048])?.G.Exact);
        Assert.Equal(AvailabilityMeasure.Unknown, Snapshot(claims, [], [])!.G);
        Assert.Equal(AvailabilityMeasure.Unknown, Snapshot([], sessions, [])!.G);
        Assert.Equal(AvailabilityMeasure.Unknown, Snapshot([], [], pins)!.G);
        var attached = pins.Select(p => new CapacityAllocation(p.SlotId, At(8), At(10))).ToArray();
        var owner = new CapacityDemand(Guid.NewGuid(), bay.SlotId, At(8), At(10), Allocations: attached);
        var truncated = Read(Current, [bay], [owner]);
        Assert.Equal(AvailabilityMeasure.Unknown, truncated.G);
        Assert.Equal(AvailabilityMeasure.Unknown, truncated.W);
        foreach (var supplied in new[] { new ReservationAvailabilityFacts(claims, [], [], 0),
            new ReservationAvailabilityFacts([], sessions, [], 0), new ReservationAvailabilityFacts([], [], pins, 0) })
        {
            var point = supplied.Calculate(Current, [bay], AvailabilityCoverage.Complete, default);
            Assert.Equal(AvailabilityMeasure.Unknown, point.G);
            Assert.Equal(AvailabilityMeasure.Unknown, point.W);
            Assert.Equal(0, supplied.Calculate(Interval(), [bay], AvailabilityCoverage.Complete, default).B.Exact);
        }

        foreach (var family in new[] { AvailabilityCoverage.Visits, AvailabilityCoverage.Allocations, AvailabilityCoverage.Reservations })
        {
            var scopeCoverage = AvailabilityCoverage.Complete & ~family;
            var result = Read(Current, [bay], coverage: scopeCoverage);
            Assert.Equal(AvailabilityMeasure.Unknown, result.G);
            Assert.Equal(AvailabilityMeasure.Unknown, result.W);
            Assert.Equal(0, Read(Interval(), [bay], quota: 0, coverage: scopeCoverage).B.Exact);
        }
    }

    [Fact]
    public void SignedExactMinimumZeroAndUnknownRemainDistinct()
    {
        var five = Enumerable.Range(0, 5).Select(_ => Bay()).ToArray();
        var claim = new CapacityDemand(Guid.NewGuid(), five[0].SlotId, At(9), At(10), AcceptedProtection: TimeSpan.FromHours(2));
        foreach (int unlocated in new[] { 3, 4 })
        {
            CapacityVisit[] visits = [Visit(five[0].SlotId), .. Enumerable.Range(0, unlocated).Select(_ => Visit())];
            Assert.Equal(AvailabilityMeasure.Known(4 - 1 - unlocated), Read(Current, five, [claim], visits).W);
        }
        CapacityVisit[] full = [.. five.Select(b => Visit(b.SlotId)), Visit(), Visit()];
        Assert.Equal(AvailabilityMeasure.Known(-2), Read(Current, five, visits: full).W);
        var uncertain = five[0] with { EligibleAtPoint = null };
        Minimum(Read(Current, [uncertain]).W, 0, 0, 1);
        Minimum(Read(Current, [uncertain], visits: [Visit()]).W, -1, -1, 0);
        Assert.Equal(AvailabilityMeasure.Unknown, Read(Current, [uncertain], coverage: AvailabilityCoverage.None).W);
    }
}
