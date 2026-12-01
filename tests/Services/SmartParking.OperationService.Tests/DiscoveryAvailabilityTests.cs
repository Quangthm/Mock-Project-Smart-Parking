using SmartParking.OperationService.Application.Reservations;
using SmartParking.OperationService.Domain.Entities;
using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.OperationService.Tests;

public sealed class DiscoveryAvailabilityTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 27, 8, 0, 0, TimeSpan.Zero);
    private static readonly ReservationInterval Stay = new(Now.AddHours(1), Now.AddHours(2));

    private static int? Count(ReservationAvailabilityFacts facts, Guid[] slots, ReservationInterval? stay,
        DateTimeOffset at, TimeSpan projection, CancellationToken ct)
    {
        var result = facts.Calculate(new(AvailabilityTarget.PurposeFor(null, stay), "CAR", at, stay?.Start ?? at, projection,
            stay, stay, stay is null ? null : true),
            slots.Select(id => new NamedCapacityResource(id, ["CAR"], true, true)).ToArray(), AvailabilityCoverage.Complete, ct);
        return stay is null ? result.GenerallyAvailableCount : result.BookableCount;
    }

    [Theory]
    [InlineData(null, 3)]
    [InlineData(0, 0)]
    [InlineData(3, 1)]
    [InlineData(-1, null)]
    public void PeakQuotaIncludesBufferedTailsAndOnlyMatchingCategory(int? quota, int? expected)
    {
        Guid[] free = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];
        var buffered = new ReservationInterval(Stay.Start, Stay.End.AddMinutes(5));
        var middle = Stay.End.AddMinutes(2);
        ReservationRow Claim(DateTimeOffset start, DateTimeOffset end, string category = "CAR") => new()
        {
            Id = Guid.NewGuid(), TargetSlotId = Guid.NewGuid(), VehicleType = category,
            ExpectedStartTime = start, ExpectedEndTime = end, Status = "CONFIRMED"
        };
        var first = Claim(Stay.Start, middle.AddMinutes(1));
        var facts = new ReservationAvailabilityFacts([first, Claim(middle, buffered.End),
            Claim(Stay.Start, buffered.End, "MOTORCYCLE"), Claim(buffered.End, buffered.End.AddHours(1))], [], [], quota);
        Assert.Equal(expected, Count(facts, free, buffered, Now, TimeSpan.Zero, default));
    }

    [Fact]
    public void AvailabilityRequiresTheSameSlotForEverySegment()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var middle = Stay.Start.AddMinutes(30);
        CapacityDemand[] bookings = [new(Guid.NewGuid(), first, Stay.Start, middle),
            new(Guid.NewGuid(), second, middle, Stay.End)];
        Assert.Equal(0, ReservationAvailability.Calculate(new(AvailabilityEvaluationPurpose.Interval, "CAR", Now, Stay.Start, TimeSpan.Zero, Stay, Stay, true),
            [new(first, ["CAR"], true, true), new(second, ["CAR"], true, true)], bookings, [], [], null, AvailabilityCoverage.Complete, default).BookableCount);
    }

    [Fact]
    public void CurrentIgnoresQuotaAndHorizonAndDiscoveryExcludesNoArrivingSession()
    {
        var located = Guid.NewGuid();
        var free = Guid.NewGuid();
        var visit = new ParkingSessionRow { Id = Guid.NewGuid(), EntryTime = Now.AddDays(-1),
            VehicleType = "CAR", CurrentSlotId = located, LocationScannedAt = Now.AddMinutes(-1) };
        var unlocated = new ParkingSessionRow { Id = Guid.NewGuid(), EntryTime = Now, VehicleType = "CAR" };
        var facts = new ReservationAvailabilityFacts([], [visit, unlocated], [], 0);
        Assert.Equal(1, Count(facts, [located, free], null, Now, TimeSpan.Zero, default));
        Assert.Equal(0, Count(facts, [located, free], Stay, Now, TimeSpan.Zero, default));
        Assert.Equal(2, Count(facts with { MaxReservationQuota = null },
            [located, free], Stay, Now, TimeSpan.FromMinutes(20), default));
        Assert.Null(visit.ExitTime);
    }

    [Fact]
    public void UnresolvedAllocationMakesExactCountUnknownOnlyForAffectedCandidates()
    {
        var slot = Guid.NewGuid();
        var other = Guid.NewGuid();
        var facts = new ReservationAvailabilityFacts([], [], [new SlotAllocationRow {
            Id = Guid.NewGuid(), SlotId = slot, AllocationStatus = "RESERVED",
            AllocatedStartTime = Stay.Start, AllocatedEndTime = Stay.End }], null);
        Assert.Null(Count(facts, [slot, other], Stay, Now, TimeSpan.Zero, default));
        Assert.Equal(1, Count(facts, [other], Stay, Now, TimeSpan.Zero, default));
    }

    [Fact]
    public void CountRejectsDuplicateIdentitiesAndHonorsCancellation()
    {
        var slot = Guid.NewGuid();
        var facts = new ReservationAvailabilityFacts([], [], [], null);
        Assert.Throws<ArgumentException>(() => Count(facts, [slot, slot], Stay, Now, TimeSpan.Zero, default));
        Assert.Throws<OperationCanceledException>(() => Count(facts, [], Stay, Now, TimeSpan.Zero,
            new CancellationToken(canceled: true)));
    }

    private static readonly Guid A01 = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid A02 = Guid.Parse("00000000-0000-0000-0000-000000000002");
    private static DateTimeOffset Time(int hour, int minute = 0) => new(2026, 11, 28, hour, minute, 0, TimeSpan.Zero);
    private static readonly NamedCapacityResource[] Bays = [new(A01, ["CAR"], true, true), new(A02, ["CAR"], true, true)];

    private static ReservationRow Booking(string status = "CONFIRMED", int protectionMinutes = 240,
        DateTimeOffset? start = null, DateTimeOffset? end = null, DateTimeOffset? claimEnd = null)
    {
        var accepted = System.Text.Json.JsonSerializer.Serialize(new
        {
            Values = new Dictionary<string, int> { ["RESERVATION_PROTECTION_WINDOW"] = protectionMinutes }
        });
        var pending = status == "PENDING_PAYMENT";
        var deposit = pending ? 100m : 0m;
        var row = ReservationRow.PrepareQuote(Guid.NewGuid(), Guid.NewGuid(), "51A12345", Guid.NewGuid(), Guid.NewGuid(),
            A01, "PAYOS", start ?? Time(10, 15), end ?? Time(12, 15), claimEnd ?? end ?? Time(12, 15),
            Time(5), pending ? Time(6, 35) : null, deposit, 0m, deposit, "VND", accepted, Guid.NewGuid(),
            Time(5, 5), "tariff", "coverage", false);
        row.Status = status;
        return row;
    }

    private static AvailabilityCalculation Read(ReservationAvailabilityFacts facts, DateTimeOffset evaluated,
        DateTimeOffset? point = null, ReservationInterval? stay = null, int? projectionMinutes = 240,
        string category = "CAR", NamedCapacityResource[]? bays = null, bool complete = true) =>
        facts.Calculate(new(AvailabilityTarget.PurposeFor(point, stay), category, evaluated, stay?.Start ?? point ?? evaluated,
            projectionMinutes is int minutes ? TimeSpan.FromMinutes(minutes) : null, stay, stay, stay is null ? null : true), bays ?? Bays,
            complete ? AvailabilityCoverage.Complete : AvailabilityCoverage.Complete & ~(AvailabilityCoverage.PointStock | AvailabilityCoverage.StayStock), default);


    [Theory]
    [InlineData(5, false, 4, 3)]
    [InlineData(5, true, 3, 2)]
    [InlineData(6, true, 4, 3)]
    [InlineData(57, false, 56, 55)]
    [InlineData(1, false, 0, -1)]
    public void CurrentWalkInHeadroomTracksActualVisitAndAcceptedEntitlement(int size, bool backup, int general, int headroom)
    {
        var resources = Enumerable.Range(0, size).Select(i => new NamedCapacityResource(
            i == 0 ? A01 : Guid.NewGuid(), ["CAR"], true, true, FixedBackup: backup && i == size - 1)).ToArray();
        var booking = Booking();
        Assert.Null(booking.ZeroReceiptId);
        var visit = new ParkingSessionRow { Id = Guid.NewGuid(), EntryTime = Time(5), CurrentSlotId = A01, VehicleType = "CAR" };
        var facts = new ReservationAvailabilityFacts([booking], [visit], [], null);
        AvailabilityCalculation At(DateTimeOffset time) => Read(facts, time, bays: resources);
        Assert.Equal(general, At(Time(6, 15).AddTicks(-1)).WalkInAdmissibleCount);
        foreach (var time in new[] { Time(6, 15), Time(7) })
        {
            var result = At(time);
            Assert.Equal(general, result.GenerallyAvailableCount);
            Assert.Equal(headroom, result.WalkInAdmissibleCount);
            var first = result.Resources[0];
            Assert.True(first.ActuallyOccupied);
            Assert.True(first.AdvanceProtection);
            Assert.False(first.GenerallyAvailable);
            Assert.Equal("PROTECTED", first.Overlay);
            Assert.All(result.Resources.Skip(1).Where(x => x.FixedBackup == false), x => Assert.True(x.GenerallyAvailable));
        }

        visit.ReservationId = booking.Id;
        Assert.Equal(general, At(Time(7)).WalkInAdmissibleCount);
        visit.ReservationId = null;
        booking.Status = "CANCELLED";
        Assert.Equal(general, At(Time(7)).WalkInAdmissibleCount);
        visit.ExitTime = Time(7);
        Assert.Equal(general + 1, At(Time(7)).WalkInAdmissibleCount);
        booking.Status = "CONFIRMED";
        Assert.Equal(general, At(Time(7)).WalkInAdmissibleCount);
        Assert.True(At(Time(7)).Resources[0].AdvanceProtection);
        Assert.Equal(general, Read(facts, Time(7), point: Time(8), bays: resources).WalkInAdmissibleCount);
        Assert.Null(Read(facts, Time(7), stay: new(Time(8), Time(9)), bays: resources).WalkInAdmissibleCount);
    }


    [Theory]
    [InlineData(-1, 4, 3)]
    [InlineData(0, 5, 4)]
    [InlineData(1, 5, 4)]
    public void AvE2dProjectedAdmissionsAndProtection(int cutoffOffset, int occupiedHeadroom, int protectedHeadroom)
    {
        var stock = FiveCarBays();
        var point = Time(9).AddTicks(cutoffOffset);
        AvailabilityCalculation Forecast(ReservationRow[] claims, params ParkingSessionRow[] visits) =>
            Read(new(claims, visits, [], null), Time(8), point: point, bays: stock, projectionMinutes: 60);
        Assert.Equal(AvailabilityMeasure.Known(5), Forecast([]).W);
        Assert.Equal(AvailabilityMeasure.Inapplicable, Forecast([]).B);
        var unlocated = Admitted();
        var admission = Forecast([], unlocated);
        Assert.Equal(5, admission.G.Exact);
        Assert.Equal(occupiedHeadroom, admission.W.Exact);
        Assert.Null(unlocated.ExitTime);
        var car = Admitted(A01);
        var bike = Admitted(A01);
        bike.VehicleType = "MOTORCYCLE";
        foreach (var visit in new[] { car, bike })
        {
            var occupied = Forecast([], visit);
            Assert.Equal(occupiedHeadroom, occupied.G.Exact);
            Assert.Equal(occupiedHeadroom, occupied.W.Exact);
            Assert.True(occupied.Resources[0].ActuallyOccupied);
            Assert.Equal(cutoffOffset < 0, occupied.Resources[0].OccupiedAtTarget);
            var protectedBay = Forecast([Booking()], visit);
            Assert.Equal(4, protectedBay.G.Exact);
            Assert.Equal(protectedHeadroom, protectedBay.W.Exact);
        }
        var deficit = Forecast([Booking()], car, Admitted(), Admitted(), Admitted(), Admitted());
        Assert.Equal(AvailabilityMeasure.Known(cutoffOffset < 0 ? -1 : 4), deficit.W);
        Assert.Equal(AvailabilityMeasure.Inapplicable,
            Read(new([], [], [], null), Time(8), point, category: "MOTORCYCLE").W);
    }

    [Fact]
    public void AvE2dLinkedOwnersAndFiniteAssignments()
    {
        var stock = FiveCarBays();
        var owner = Booking();
        var entrant = Admitted(reservation: owner.Id);
        var facts = new ReservationAvailabilityFacts([owner], [entrant], [], null);
        AvailabilityCalculation Point(DateTimeOffset target, int? minutes = 240) =>
            Read(facts, Time(6), point: target, bays: stock, projectionMinutes: minutes);
        Assert.Equal(AvailabilityMeasure.Known(4), Point(Time(7), null).W);
        Assert.Equal(5, Point(Time(6, 14)).G.Exact);
        Assert.Equal(4, Point(Time(6, 14)).W.Exact);
        Assert.Equal(4, Point(Time(7)).W.Exact);
        entrant.CurrentSlotId = A01;
        Assert.Equal(4, Point(Time(7)).W.Exact);
        entrant.CurrentSlotId = null;
        owner.Status = "CANCELLED";
        owner.ActiveClaimSlotId = null;
        Assert.Equal(5, Point(Time(7)).G.Exact);
        Assert.Equal(4, Point(Time(7)).W.Exact);

        owner = Booking("PARKING", start: Time(7), end: Time(8), claimEnd: Time(8, 15));
        entrant.ReservationId = owner.Id;
        entrant.CurrentSlotId = A02;
        entrant.LocationScannedAt = Time(6);
        var tail = new SlotAllocationRow { Id = Guid.NewGuid(), SlotId = A02, AllocationStatus = "OCCUPIED",
            ReservationId = owner.Id, ParkingSessionId = entrant.Id, AllocatedStartTime = Time(6), AllocatedEndTime = Time(9) };
        facts = new([owner], [entrant], [tail], null);
        foreach (var target in new[] { Time(8), Time(8, 15), Time(8, 59) })
        {
            var calc = Point(target, 0);
            Assert.Equal(4, calc.W.Exact);
            Assert.True(calc.Resources[0].GenerallyAvailable);
            Assert.True(calc.Resources[1].ActuallyOccupied);
            Assert.False(calc.Resources[1].OccupiedAtTarget);
            Assert.True(calc.Resources[1].EffectiveAllocation);
        }
        Assert.Equal(5, Point(Time(9), 0).W.Exact);
        var protectedNext = Booking(start: Time(10), end: Time(11));
        protectedNext.TargetSlotId = protectedNext.ActiveClaimSlotId = A02;
        foreach (var duration in new int?[] { 0, null })
        {
            facts = new([protectedNext, owner], [entrant], [tail], null);
            Assert.Equal(AvailabilityMeasure.Known(3), Point(Time(8, 30), duration).W);
        }
        // A reserved bay without a physical assignment witness contributes no recovery.
        tail.AllocationStatus = "RESERVED";
        tail.ParkingSessionId = null;
        facts = new([protectedNext, owner], [], [tail], null);
        Assert.Equal(AvailabilityMeasure.Known(4), Point(Time(8, 30), 0).W);
        tail.AllocationStatus = "OCCUPIED";
        tail.ParkingSessionId = Guid.NewGuid();
        facts = new([owner], [entrant], [tail], null);
        Assert.Null(Point(Time(8, 30), 0).W.Exact);

        var reserved = new SlotAllocationRow { Id = Guid.NewGuid(), SlotId = A01, AllocationStatus = "RESERVED",
            ReservationId = owner.Id, AllocatedStartTime = Time(6), AllocatedEndTime = Time(9) };
        facts = new([owner], [], [reserved], null);
        Assert.Equal(AvailabilityMeasure.Known(4), Point(Time(8, 30), 0).W);
        Assert.False(Point(Time(8, 30), 0).Resources[0].ActuallyOccupied);

        var independent = Admitted(A01);
        owner = Booking(claimEnd: Time(12, 30));
        facts = new([owner], [independent], [], null);
        Assert.Equal(4, Point(Time(6, 15).AddTicks(-1)).W.Exact);
        Assert.Equal(3, Point(Time(6, 15)).W.Exact);
        Assert.Equal(4, Point(Time(10, 15), 600).W.Exact);
        Assert.Equal(4, Point(Time(12, 29), 0).W.Exact);
        Assert.Equal(5, Point(Time(12, 30), 0).W.Exact);
        var later = Booking(start: Time(12, 30), end: Time(13));
        facts = new([owner, later], [independent], [], null);
        Assert.Equal(3, Point(Time(9)).W.Exact);
        facts = new([Booking("PENDING_PAYMENT")], [], [], null);
        Assert.True(Point(Time(6, 34)).Resources[0].UnpaidCommitment);
        Assert.False(Point(Time(6, 35)).Resources[0].UnpaidCommitment);
        Assert.Equal(5, Point(Time(6, 34)).W.Exact);
        Assert.Equal(5, Point(Time(11)).W.Exact);
    }

    [Fact]
    public void OccupiedBayCanHideMissingProtectionFromDistinctCount()
    {
        var booking = Booking();
        booking.AcceptedOperationalPolicySnapshot = null;
        var visit = new ParkingSessionRow { Id = Guid.NewGuid(), EntryTime = Time(5), CurrentSlotId = A01, VehicleType = "CAR" };
        var facts = new ReservationAvailabilityFacts([booking], [visit], [], null);
        var result = Read(facts, Time(7));
        Assert.Equal(1, result.GenerallyAvailableCount);
        Assert.Null(result.WalkInAdmissibleCount);
        var missingClaimant = Booking("PARKING");
        Assert.Null(Read(facts with { Reservations = [missingClaimant] }, Time(7)).WalkInAdmissibleCount);
        visit.CurrentSlotId = null;
        visit.SessionStatus = "ACTIVE";
        Assert.Equal(1, Read(facts with { Reservations = [] }, Time(7)).WalkInAdmissibleCount);
        visit.CurrentSlotId = A02;
        Assert.Equal(1, Read(facts with { Reservations = [] }, Time(7)).WalkInAdmissibleCount);
    }

    [Fact]
    public void DifferentAffectedBaysProduceSignedDeficitAndOtherCategoryStaysScoped()
    {
        var first = Booking();
        var second = Booking();
        second.TargetSlotId = second.ActiveClaimSlotId = A02;
        var visitors = new[] { A01, A02 }.Select(id => new ParkingSessionRow
        {
            Id = Guid.NewGuid(), VehicleType = "CAR", CurrentSlotId = id, EntryTime = Time(5)
        }).ToArray();
        NamedCapacityResource[] resources = [.. Bays, new(Guid.NewGuid(), ["CAR"], true, true)];
        var facts = new ReservationAvailabilityFacts([first, second], visitors, [], null);
        var result = Read(facts, Time(7), bays: resources);
        Assert.Equal(1, result.GenerallyAvailableCount);
        Assert.Equal(-1, result.WalkInAdmissibleCount);

        second.VehicleType = "MOTORCYCLE";
        visitors[1].VehicleType = "MOTORCYCLE";
        NamedCapacityResource[] separate = [Bays[0], new(A02, ["MOTORCYCLE"], true, true), resources[2]];
        var car = Read(facts with { Reservations = [second], Sessions = [visitors[1]] }, Time(7), bays: separate);
        Assert.Equal(2, car.WalkInAdmissibleCount);
    }

    [Fact]
    public void CurrentHeadroomUsesCorroboratedReplacementAndDetectsContradictorySession()
    {
        var booking = Booking("PARKING");
        var claimant = new ParkingSessionRow { Id = Guid.NewGuid(), ReservationId = booking.Id, VehicleType = "CAR",
            CurrentSlotId = A02, EntryTime = Time(6), LocationScannedAt = Time(6, 30) };
        var other = new ParkingSessionRow { Id = Guid.NewGuid(), VehicleType = "MOTORCYCLE", CurrentSlotId = A01, EntryTime = Time(5) };
        var replacement = new SlotAllocationRow { Id = Guid.NewGuid(), ReservationId = booking.Id, ParkingSessionId = claimant.Id,
            SlotId = A02, AllocationStatus = "OCCUPIED", AllocatedStartTime = Time(6), AllocatedEndTime = Time(13) };
        var facts = new ReservationAvailabilityFacts([booking], [claimant, other], [replacement], null);
        NamedCapacityResource[] resources = [.. Bays, new(Guid.NewGuid(), ["CAR"], true, true)];
        var result = Read(facts, Time(7), bays: resources);
        Assert.Equal(1, result.GenerallyAvailableCount);
        Assert.Equal(1, result.WalkInAdmissibleCount);
        Assert.True(result.Resources[1].AdvanceProtection);
        Assert.False(result.Resources[0].AdvanceProtection);
        replacement.ParkingSessionId = Guid.NewGuid();
        Assert.Null(Read(facts, Time(7), bays: resources).WalkInAdmissibleCount);
        // The wrong-category occupant still physically occupies this CAR bay.
        booking.Status = "CONFIRMED";
        facts = facts with { Allocations = [], Sessions = [other] };
        Assert.Equal(1, Read(facts, Time(7), bays: resources).WalkInAdmissibleCount);
        Assert.Null(Read(facts, Time(7), category: "MOTORCYCLE", bays: resources).WalkInAdmissibleCount);
    }

    private static NamedCapacityResource[] FiveCarBays() =>
        [new(A01, ["CAR"], true, true), new(A02, ["CAR"], true, true), .. Enumerable.Range(0, 3).Select(_ => new NamedCapacityResource(Guid.NewGuid(), ["CAR"], true, true))];

    private static ParkingSessionRow Admitted(Guid? slot = null, Guid? reservation = null) => new()
    {
        Id = Guid.NewGuid(), EntryTime = Time(5), VehicleType = "CAR", CurrentSlotId = slot,
        ReservationId = reservation, SessionStatus = "ACTIVE"
    };

    [Theory]
    [InlineData(true, false, 4, 3)]
    [InlineData(false, false, 4, 3)]
    [InlineData(false, true, 3, 2)]
    public void SuccessiveEntitlementsOnOccupiedBayUseOneRecoveryUnit(bool fulfilled, bool backup, int g, int w)
    {
        var resources = FiveCarBays();
        resources[^1] = resources[^1] with { FixedBackup = backup };
        var first = Booking(fulfilled ? "PARKING" : "CONFIRMED");
        var second = Booking(start: Time(12, 15), end: Time(14, 15));
        var third = Booking(start: Time(14, 15), end: Time(16, 15));
        var visit = Admitted(A01, fulfilled ? first.Id : null);
        var facts = new ReservationAvailabilityFacts([first, second, third], [visit], [], null);
        var result = Read(facts, Time(10, 30), bays: resources);
        Assert.Equal(g, result.GenerallyAvailableCount);
        Assert.Equal(w, result.WalkInAdmissibleCount);
        Assert.True(result.Resources[0].ActuallyOccupied);
        Assert.True(result.Resources[0].AdvanceProtection);
        third.ExpectedStartTime = Time(14, 14);
        Assert.Null(Read(facts, Time(10, 30), bays: resources).WalkInAdmissibleCount);
    }

    [Fact]
    public void IndependentAdmissionConsumesOnceUntilVerifiedDeparture()
    {
        var resources = FiveCarBays();
        var visitor = Admitted();
        void Check(ParkingSessionRow[] visits, int g, int? w)
        {
            var result = Read(new([], visits, [], null), Time(7), bays: resources);
            Assert.Equal(g, result.GenerallyAvailableCount);
            Assert.Equal(w, result.WalkInAdmissibleCount);
        }
        Check([], 5, 5);
        var mixed = FiveCarBays();
        mixed[0] = mixed[0] with { CompatibleCategories = ["CAR", "MOTORCYCLE"] };
        Assert.Null(Read(new([], [], [], null), Time(7), bays: mixed).WalkInAdmissibleCount);
        Check([visitor], 5, 4);
        visitor.CurrentSlotId = A01;
        Check([visitor], 4, 4);
        visitor.CurrentSlotId = A02;
        Check([visitor], 4, 4);
        visitor.RecordDeparture(Time(7), null);
        Check([visitor], 5, 5);
        var other = Admitted();
        other.VehicleType = "MOTORCYCLE";
        Check([other], 5, 5);
        other.VehicleType = "";
        Check([other], 5, null);
        Check([Admitted(reservation: Guid.NewGuid())], 5, null);
    }

    [Theory]
    [InlineData(3, 0)]
    [InlineData(4, -1)]
    public void SignedHeadroomKeepsProtectedAndIndependentAdmissionsSeparate(int admissions, int expected)
    {
        var visits = Enumerable.Range(0, admissions).Select(_ => Admitted()).Append(Admitted(A01)).ToArray();
        var result = Read(new([Booking()], visits, [], null), Time(7), bays: FiveCarBays());
        Assert.Equal(4, result.GenerallyAvailableCount);
        Assert.Equal(expected, result.WalkInAdmissibleCount);
    }

    [Fact]
    public void ExhaustedInventoryCanHaveKnownDeficitOrUnknownDeductions()
    {
        var resources = FiveCarBays();
        ParkingSessionRow[] visits = [.. resources.Select(r => Admitted(r.SlotId)), Admitted(), Admitted()];
        var facts = new ReservationAvailabilityFacts([], visits, [], null);
        Assert.Equal(0, Read(facts, Time(7), bays: resources).GenerallyAvailableCount);
        Assert.Equal(-2, Read(facts, Time(7), bays: resources).WalkInAdmissibleCount);
        var booking = Booking();
        booking.AcceptedOperationalPolicySnapshot = null;
        Assert.Null(Read(facts with { Reservations = [booking] }, Time(7), bays: resources).WalkInAdmissibleCount);
    }

    [Fact]
    public void UnlocatedLinkedEntrantUsesItsEffectiveEntitlementOnce()
    {
        var booking = Booking("ALLOCATED");
        var session = Admitted(reservation: booking.Id);
        var facts = new ReservationAvailabilityFacts([booking], [session], [], null);
        var resources = FiveCarBays();
        var result = Read(facts, Time(7), bays: resources);
        Assert.Equal(4, result.GenerallyAvailableCount);
        Assert.Equal(4, result.WalkInAdmissibleCount);
        Assert.False(result.Resources[0].ActuallyOccupied);
        var beforeProtection = Read(facts, Time(6), bays: resources);
        Assert.Equal(5, beforeProtection.GenerallyAvailableCount);
        Assert.Equal(4, beforeProtection.WalkInAdmissibleCount);
        booking.Status = "CANCELLED";
        booking.ActiveClaimSlotId = null;
        var released = Read(facts, Time(7), bays: resources);
        Assert.Equal(5, released.GenerallyAvailableCount);
        Assert.Equal(4, released.WalkInAdmissibleCount);
        booking.Status = "ALLOCATED";
        booking.ActiveClaimSlotId = A01;
        Assert.Null(Read(facts with { Sessions = [session, Admitted(reservation: booking.Id)] }, Time(7), bays: resources).WalkInAdmissibleCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RestrictedClaimRequiresReleaseOrAuthoritativeReassignment(bool maintenance)
    {
        var resources = FiveCarBays();
        resources[0] = resources[0] with { EligibleAtPoint = !maintenance, EligibleThroughoutRequestedStay = !maintenance };
        var claim = Booking();
        var facts = new ReservationAvailabilityFacts([claim], [Admitted(A01)], [], null);
        if (maintenance) Assert.Null(Read(facts, Time(7), bays: resources).WalkInAdmissibleCount);
        claim.ActiveClaimSlotId = A02;
        var moved = Read(facts, Time(7), bays: resources);
        Assert.Equal(3, moved.GenerallyAvailableCount);
        Assert.Equal(3, moved.WalkInAdmissibleCount);
        Assert.True(moved.Resources[0].ActuallyOccupied);
        Assert.False(moved.Resources[1].ActuallyOccupied);
        Assert.True(moved.Resources[1].AdvanceProtection);
        if (!maintenance)
            Assert.Equal(2, Read(facts with { Reservations = [claim, Booking()] }, Time(7), bays: resources).WalkInAdmissibleCount);
        claim.Status = "CANCELLED";
        Assert.Equal(4, Read(facts, Time(7), bays: resources).WalkInAdmissibleCount);
    }

    [Fact]
    public void PendingHoldDoesNotGenerateWalkInProtectionBeforeOrAtDeadline()
    {
        var booking = Booking("PENDING_PAYMENT");
        var visit = new ParkingSessionRow { Id = Guid.NewGuid(), EntryTime = Time(5), CurrentSlotId = A01, VehicleType = "CAR" };
        var facts = new ReservationAvailabilityFacts([booking], [visit], [], null);
        foreach (var at in new[] { Time(6, 34), Time(6, 35) })
        {
            var result = Read(facts, at);
            Assert.False(result.Resources[0].AdvanceProtection);
            Assert.Equal(1, result.WalkInAdmissibleCount);
        }
    }

    [Fact]
    public void ProtectionAt0615PreservesEarlierOffersAndBufferedAdjacency()
    {
        var later = Booking();
        var facts = new ReservationAvailabilityFacts([later], [], [], null);
        Assert.Equal(2, Read(facts, Time(6, 14)).GenerallyAvailableCount);
        foreach (var time in new[] { Time(6, 15), Time(6, 15).AddTicks(1), Time(6, 30) })
        {
            var result = Read(facts, time);
            Assert.Equal(1, result.GenerallyAvailableCount);
            Assert.Equal("PROTECTED", result.Resources[0].Overlay);
            Assert.False(result.Resources[0].ActuallyOccupied);
        }
        AvailabilityCalculation StayUntil(DateTimeOffset effectiveEnd) =>
            Read(facts, Time(6, 15), stay: new(Time(7), effectiveEnd));
        Assert.True(StayUntil(Time(9)).Resources[0].IntervalCompatible);
        Assert.True(StayUntil(Time(10, 15)).Resources[0].IntervalCompatible);
        Assert.False(StayUntil(Time(10, 15).AddTicks(1)).Resources[0].IntervalCompatible);
        Assert.False(StayUntil(Time(10, 15).AddMinutes(5)).Resources[0].IntervalCompatible);
        facts = facts with { Reservations = [Booking(claimEnd: Time(12, 20))] };
        Assert.False(Read(facts, Time(6), stay: new(Time(12, 15), Time(13))).Resources[0].IntervalCompatible);
        Assert.True(Read(facts, Time(6), stay: new(Time(12, 20), Time(13))).Resources[0].IntervalCompatible);
    }

    [Fact]
    public void ConfirmedZeroNeedsNoReceiptAndUsesItsOwnAcceptedWindow()
    {
        var row = Booking(protectionMinutes: 30);
        Assert.Equal(0m, row.DepositAmount);
        var facts = new ReservationAvailabilityFacts([row], [], [], null);
        Assert.False(Read(facts, Time(9, 44), projectionMinutes: 600).Resources[0].AdvanceProtection);
        Assert.True(Read(facts, Time(9, 45), projectionMinutes: 0).Resources[0].AdvanceProtection);
        Assert.True(Read(facts, Time(9, 45), projectionMinutes: 10).Resources[0].AdvanceProtection);
        Assert.Null(row.PaymentOrderId);
        Assert.Null(row.ZeroReceiptId);
    }

    [Theory]
    [InlineData("CANCELLED")]
    [InlineData("INVALIDATED")]
    [InlineData("EXPIRED")]
    [InlineData("NO_SHOW")]
    [InlineData("COMPLETED")]
    public void TerminalClaimsAndQuoteOnlySnapshotsLeaveCapacityAvailable(string status)
    {
        foreach (var rows in new ReservationRow[][] { [], [Booking(status)] })
        {
            var facts = new ReservationAvailabilityFacts(rows, [], [], null);
            Assert.False(Read(facts, Time(7)).Resources[0].AdvanceProtection);
            Assert.True(Read(facts, Time(7), stay: new(Time(11), Time(12))).Resources[0].IntervalCompatible);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("[]")]
    [InlineData("{")]
    [InlineData("{\"Values\":{\"RESERVATION_PROTECTION_WINDOW\":-1}}")]
    public void MissingAcceptedEvidenceIsUnknownOnlyWhereItAffectsTheDecision(string? snapshot)
    {
        var row = Booking();
        row.AcceptedOperationalPolicySnapshot = snapshot;
        var facts = new ReservationAvailabilityFacts([row], [], [], null);
        var result = Read(facts, Time(7));
        Assert.Null(result.GenerallyAvailableCount);
        Assert.Null(result.Resources[0].AdvanceProtection);
        Assert.Null(result.Resources[0].GenerallyAvailable);
        Assert.True(result.Resources[1].GenerallyAvailable);
        Assert.True(Read(facts, Time(6), stay: new(Time(7), Time(9))).Resources[0].IntervalCompatible);
    }

    [Fact]
    public void PositiveHoldAtDecisionTimeBlocksOnlyCommercialOverlapUntilExactDeadline()
    {
        var row = Booking("PENDING_PAYMENT");
        Assert.Equal(100m, row.DepositAmount);
        row.HoldExpiresAt = Time(6, 35);
        var facts = new ReservationAvailabilityFacts([row], [], [], null);
        var at = Time(6, 30);
        var stay = new ReservationInterval(Time(11), Time(12));
        Assert.False(Read(facts, at).Resources[0].AdvanceProtection);
        Assert.True(Read(facts, at).Resources[0].GenerallyAvailable);
        Assert.True(Read(facts, at).Resources[0].UnpaidCommitment);
        Assert.False(Read(facts, at, stay: stay).Resources[0].IntervalCompatible);
        Assert.True(Read(facts, at, point: Time(11)).Resources[0].GenerallyAvailable);
        Assert.True(Read(facts, Time(6, 35), stay: stay).Resources[0].IntervalCompatible);
        Assert.True(Read(facts, Time(6, 36), stay: stay).Resources[0].IntervalCompatible);
        row.HoldExpiresAt = null;
        Assert.Null(Read(facts, at, stay: stay).Resources[0].IntervalCompatible);
        row.HoldExpiresAt = Time(13);
        Assert.Null(Read(facts, at, stay: stay).Resources[0].IntervalCompatible);
        row.Status = "CONFIRMED";
        Assert.True(Read(facts, at).Resources[0].AdvanceProtection);
    }

    [Fact]
    public void LinkedAndIndependentObservationsSurviveProjectionAndOverlayPrecedence()
    {
        var earlier = Booking("ALLOCATED", start: Time(7), end: Time(9));
        var later = Booking();
        var assignment = new SlotAllocationRow { Id = Guid.NewGuid(), SlotId = A01, ReservationId = earlier.Id,
            AllocationStatus = "RESERVED", AllocatedStartTime = Time(7), AllocatedEndTime = Time(9) };
        var facts = new ReservationAvailabilityFacts([earlier, later], [], [assignment], null);
        var usable = Read(facts, Time(7)).Resources[0];
        Assert.Equal("RESERVED", usable.Overlay);
        Assert.True(usable.CommercialCommitment);
        Assert.True(usable.AdvanceProtection);
        Assert.Equal("PROTECTED", Read(facts, Time(9)).Resources[0].Overlay);
        var visit = new ParkingSessionRow { Id = Guid.NewGuid(), CurrentSlotId = A01, VehicleType = "CAR",
            EntryTime = Time(5).AddDays(-1), LocationScannedAt = Time(5) };
        facts = facts with { Sessions = [visit] };
        var other = Read(facts, Time(7));
        Assert.Equal("PROTECTED", other.Resources[0].Overlay);
        Assert.True(other.Resources[0].ActuallyOccupied);
        Assert.True(other.Resources[0].EffectiveAllocation);
        Assert.Equal(1, other.GenerallyAvailableCount);
        visit.ReservationId = earlier.Id;
        assignment.ParkingSessionId = visit.Id;
        assignment.AllocationStatus = "OCCUPIED";
        var linked = Read(facts, Time(7));
        Assert.True(linked.Resources[0].ActuallyOccupied);
        Assert.True(linked.Resources[0].OccupiedAtTarget);
        Assert.Equal("RESERVED", linked.Resources[0].Overlay);
        Assert.Equal(1, linked.GenerallyAvailableCount);
        Assert.Equal(0, linked.WalkInAdmissibleCount);
        visit.ExitTime = Time(9);
        var departed = Read(facts, Time(9));
        Assert.False(departed.Resources[0].ActuallyOccupied);
        Assert.Equal("PROTECTED", departed.Resources[0].Overlay);
    }

    [Fact]
    public void VisibleOccupationUsesTheRollingForecastAndRecordedDeparture()
    {
        var visible = Guid.NewGuid();
        var visit = Admitted(visible);
        var facts = new ReservationAvailabilityFacts([], [visit], [], null);
        ResourceOccupationObservation Observe(DateTimeOffset now, DateTimeOffset? point, TimeSpan? horizon)
        {
            var target = new AvailabilityTarget(AvailabilityTarget.PurposeFor(point, null), "CAR", now, point ?? now, horizon);
            return Assert.Single(facts.Calculate(target, Bays, AvailabilityCoverage.Complete, default, [visible]).OccupationObservations);
        }
        var fourHours = TimeSpan.FromHours(4);
        var occupied = new ResourceOccupationObservation(visible, true, true);
        var beyond = new ResourceOccupationObservation(visible, true, false);
        Assert.Equal(occupied, Observe(Time(8), null, null));
        Assert.Equal(occupied, Observe(Time(8), Time(12).AddTicks(-1), fourHours));
        Assert.Equal(beyond, Observe(Time(8), Time(12), fourHours));
        Assert.Equal(beyond, Observe(Time(8), Time(13), fourHours));
        Assert.Equal(occupied, Observe(Time(9), Time(12), fourHours));
        Assert.Null(visit.ExitTime);
        Assert.Equal(visible, visit.CurrentSlotId);
        visit.RecordDeparture(Time(10), null);
        Assert.Equal(new(visible, false, false), Observe(Time(10), null, null));
    }

    [Fact]
    public void VisibleOccupationPreservesIndependentEvidenceFamilies()
    {
        var visible = Guid.NewGuid();
        var visit = Admitted(visible);
        var claim = Booking(start: Time(7), end: Time(10));
        var facts = new ReservationAvailabilityFacts([claim], [visit], [], null);
        var target = new AvailabilityTarget(AvailabilityEvaluationPurpose.FuturePoint, "CAR", Time(7), Time(8), null);
        AvailabilityCalculation Run(ReservationAvailabilityFacts source, AvailabilityCoverage coverage, TimeSpan? projection) =>
            source.Calculate(target with { OccupancyValidity = projection }, Bays, coverage, default, [A01, visible]);
        foreach (var policy in new TimeSpan?[] { null, TimeSpan.FromMinutes(-1) })
        {
            var observations = Run(facts, AvailabilityCoverage.Complete, policy).OccupationObservations;
            Assert.Contains(new ResourceOccupationObservation(visible, true, null), observations);
            Assert.Contains(new ResourceOccupationObservation(A01, false, false), observations);
        }
        var invalid = facts with { Sessions = [visit, visit] };
        foreach (var result in new[] { Run(facts, AvailabilityCoverage.Complete & ~AvailabilityCoverage.Visits, null),
            Run(invalid, AvailabilityCoverage.Complete, null) })
        {
            Assert.Equal(2, result.OccupationObservations.Count);
            Assert.All(result.OccupationObservations, row =>
            {
                Assert.Null(row.ActuallyOccupied);
                Assert.Null(row.OccupiedAtTarget);
            });
            Assert.True(result.Resources[0].CommercialCommitment);
            Assert.False(result.Resources[0].GenerallyAvailable);
        }
        var uncertainClaims = Run(facts, AvailabilityCoverage.Complete & ~AvailabilityCoverage.Reservations, TimeSpan.FromHours(4));
        Assert.Null(uncertainClaims.Resources[0].CommercialCommitment);
        Assert.Contains(new ResourceOccupationObservation(visible, true, true), uncertainClaims.OccupationObservations);
    }

    [Fact]
    public void VisibleOccupationDoesNotConsumeProtectionOrAdmissionHeadroom()
    {
        var bays = FiveCarBays();
        var booking = Booking();
        var at = new AvailabilityTarget(AvailabilityEvaluationPurpose.Current, "CAR", Time(7), Time(7), null);
        void Check(ParkingSessionRow[] visits, int g, int w)
        {
            var facts = new ReservationAvailabilityFacts([booking], visits, [], null);
            foreach (var ids in new Guid[]?[] { null, [A02], [A01, A02] })
            {
                var result = facts.Calculate(at, bays, AvailabilityCoverage.Complete, default, ids);
                Assert.Equal(AvailabilityMeasure.Known(g), result.G);
                Assert.Equal(AvailabilityMeasure.Known(w), result.W);
            }
        }
        Check([], 4, 4);
        Check([Admitted(A01)], 4, 3);
        Check([Admitted(A01), Admitted(), Admitted(), Admitted(), Admitted()], 4, -1);
        Check([Admitted(A01, booking.Id)], 4, 4);
        Check([Admitted(A02)], 3, 3);
    }

    [Fact]
    public void VisibleOccupationForecastLeavesPhysicalGuardOnTheRecordedLocation()
    {
        var visible = Guid.NewGuid();
        CapacityVisit[] visits = [new(Guid.NewGuid(), null, visible, Time(6), "MOTORCYCLE")];
        var now = Time(7);
        var future = now.AddHours(4);
        AvailabilityDecision Guard() => ReservationAvailability.EvaluatePhysicalOccupancy(visible, now, [], visits, []);
        Assert.Equal("CAPACITY_UNAVAILABLE", Guard().Rejection);
        var calculation = ReservationAvailability.Calculate(new(AvailabilityEvaluationPurpose.FuturePoint, "CAR", now,
            future, TimeSpan.FromHours(4)), Bays, [], visits, [], null, AvailabilityCoverage.Complete, default, [visible]);
        Assert.Equal(new(visible, true, false), Assert.Single(calculation.OccupationObservations));
        Assert.Equal("CAPACITY_UNAVAILABLE", Guard().Rejection);
    }

    [Fact]
    public void VisibleOccupationSkipsElapsedSelectionsAndHonorsCancellationDuringProjection()
    {
        var facts = new ReservationAvailabilityFacts([], [], [], null);
        var target = new AvailabilityTarget(AvailabilityEvaluationPurpose.FuturePoint, "CAR", Time(7), Time(6), null);
        Assert.Empty(facts.Calculate(target, Bays, AvailabilityCoverage.Complete, default, [A01]).OccupationObservations);
        using var cancelled = new CancellationTokenSource();
        IEnumerable<Guid> CancelBetweenIds()
        {
            yield return A01;
            cancelled.Cancel();
            yield return A02;
        }
        Assert.ThrowsAny<OperationCanceledException>(() => facts.Calculate(target with { TargetAt = Time(8) },
            Bays, AvailabilityCoverage.Complete, cancelled.Token, CancelBetweenIds()));
    }

    [Fact]
    public void RollingForecastEndsAtHorizonWithoutReleasingPhysicalObservation()
    {
        var visit = new ParkingSessionRow { Id = Guid.NewGuid(), ReservationId = Guid.NewGuid(), CurrentSlotId = A01,
            VehicleType = "MOTORCYCLE", EntryTime = Time(7).AddDays(-2), LocationScannedAt = Time(7).AddDays(-2) };
        var facts = new ReservationAvailabilityFacts([], [visit], [], null);
        Assert.True(Read(facts, Time(8), point: Time(12).AddTicks(-1)).Resources[0].OccupiedAtTarget);
        foreach (var at in new[] { Time(12), Time(13) })
        {
            var slot = Read(facts, Time(8), point: at).Resources[0];
            Assert.True(slot.ActuallyOccupied);
            Assert.False(slot.OccupiedAtTarget);
            Assert.True(slot.GenerallyAvailable);
        }
        Assert.True(Read(facts, Time(9), point: Time(12)).Resources[0].OccupiedAtTarget);
        Assert.True(Read(facts, Time(8), projectionMinutes: 0).Resources[0].OccupiedAtTarget);
        Assert.False(Read(facts, Time(8), point: Time(8).AddTicks(1), projectionMinutes: 0).Resources[0].OccupiedAtTarget);
        Assert.Null(Read(facts, Time(8), point: Time(9), projectionMinutes: null).GenerallyAvailableCount);
        Assert.Null(visit.ExitTime);
        Assert.Equal(A01, visit.CurrentSlotId);
    }

    [Fact]
    public void ObservedReplacementAndFiniteTailSurviveForecastExpiry()
    {
        var booking = Booking("PARKING");
        var visit = new ParkingSessionRow { Id = Guid.NewGuid(), ReservationId = booking.Id, CurrentSlotId = A02,
            VehicleType = "CAR", EntryTime = Time(10), LocationScannedAt = Time(10, 15) };
        var replacement = new SlotAllocationRow { Id = Guid.NewGuid(), ReservationId = booking.Id,
            ParkingSessionId = visit.Id, SlotId = A02, AllocationStatus = "OCCUPIED",
            AllocatedStartTime = Time(10, 15), AllocatedEndTime = Time(13) };
        var facts = new ReservationAvailabilityFacts([booking], [visit], [replacement], null);
        foreach (var target in new[] { Time(11), Time(12, 30) })
        {
            var result = Read(facts, Time(10, 30), point: target, projectionMinutes: 10);
            Assert.True(result.Resources[0].GenerallyAvailable);
            Assert.False(result.Resources[1].GenerallyAvailable);
            Assert.True(result.Resources[1].ActuallyOccupied);
            Assert.False(result.Resources[1].OccupiedAtTarget);
            Assert.True(result.Resources[1].EffectiveAllocation);
            Assert.Equal(target < booking.ExpectedEndTime, result.Resources[1].CommercialCommitment);
        }
        Assert.Equal(2, Read(facts, Time(10, 30), Time(13), projectionMinutes: 10).GenerallyAvailableCount);
        visit.CurrentSlotId = A01;
        Assert.Null(Read(facts, Time(10, 30), Time(11)).GenerallyAvailableCount);
        booking.ActiveClaimSlotId = A02;
        var misplaced = Read(facts, Time(10, 30), Time(11));
        Assert.True(misplaced.Resources[0].ActuallyOccupied);
        Assert.False(misplaced.Resources[0].EffectiveAllocation);
        Assert.True(misplaced.Resources[1].EffectiveAllocation);
        Assert.True(misplaced.Resources[1].CommercialCommitment);
        Assert.True(misplaced.Resources[1].RequiresReconciliation);
        Assert.Null(misplaced.Resources[1].GenerallyAvailable);
    }

    [Fact]
    public void CategoryCompatibilityQuotaAndFixedBackupUseDistinctResourceIdentities()
    {
        var carOnly = new NamedCapacityResource(A02, ["CAR"], true, true);
        var bikeOnly = new NamedCapacityResource(A01, ["MOTORCYCLE"], true, true);
        var visit = new ParkingSessionRow { Id = Guid.NewGuid(), VehicleType = "MOTORCYCLE",
            EntryTime = Time(5), CurrentSlotId = A01 };
        var facts = new ReservationAvailabilityFacts([], [visit], [], 0);
        NamedCapacityResource[] bays = [bikeOnly, carOnly];
        Assert.Equal(0, Read(facts, Time(7), category: "MOTORCYCLE", bays: bays).GenerallyAvailableCount);
        Assert.Equal(1, Read(facts, Time(7), bays: bays).GenerallyAvailableCount);
        visit.CurrentSlotId = A02;
        Assert.Equal(1, Read(facts, Time(7), category: "MOTORCYCLE", bays: bays).GenerallyAvailableCount);
        Assert.Equal(0, Read(facts, Time(7), bays: bays).GenerallyAvailableCount);
        visit.CurrentSlotId = A01;
        var backup = Read(facts, Time(7), bays: [Bays[0] with { FixedBackup = true }, carOnly]);
        Assert.True(backup.Resources[0].ActuallyOccupied);
        Assert.True(backup.Resources[0].FixedBackup);
        Assert.Equal("BACKUP", backup.Resources[0].Overlay);
        Assert.Equal(backup.Resources.Count(r => r.GenerallyAvailable == true), backup.GenerallyAvailableCount);
        var interval = Read(facts, Time(7), stay: new(Time(12), Time(13)));
        Assert.All(interval.Resources, r => Assert.True(r.IntervalCompatible));
        Assert.Equal(0, interval.BookableCount);
        Assert.Equal(0, Read(facts, Time(7), bays: []).GenerallyAvailableCount);
        Assert.Null(Read(facts, Time(7), bays: [], complete: false).GenerallyAvailableCount);
        Assert.Null(Read(facts, Time(7), bays: [carOnly with { EligibleAtPoint = null }]).GenerallyAvailableCount);
    }

    [Fact]
    public void AdmissionKeepsClaimantExclusionAndRejectionOrder()
    {
        var proposed = new CapacityDemand(Guid.NewGuid(), A01, Time(7), Time(9));
        var later = new CapacityDemand(Guid.NewGuid(), A01, Time(10, 15), Time(12, 15),
            AcceptedProtection: TimeSpan.FromHours(4));
        var occupying = new CapacityVisit(Guid.NewGuid(), null, A01, Time(5));
        var orphan = new CapacityAllocation(A01, Time(7), Time(9), ReservationId: Guid.NewGuid());
        AvailabilityDecision Decide(CapacityDemand[] others, int? quota, CapacityVisit[] visits, CapacityAllocation[] orphans) =>
            ReservationAvailability.Evaluate(proposed, others, visits, quota, Time(6), TimeSpan.FromHours(4), orphans);
        Assert.True(Decide([proposed, later], 1, [], []).Allowed);
        Assert.True(Decide([later with { Start = proposed.End }], null, [], []).Allowed);
        Assert.Equal("RESERVATION_QUOTA_EXCEEDED", Decide([later with { Start = Time(8) }], 0, [occupying], [orphan]).Rejection);
        Assert.Equal("SLOT_TIME_CONFLICT", Decide([later with { Start = Time(7) }], 0, [occupying], [orphan]).Rejection);
        Assert.Equal("RESERVATION_QUOTA_EXCEEDED", Decide([later], 0, [occupying], [orphan]).Rejection);
        Assert.Equal("OCCUPANCY_RECONCILIATION_REQUIRED", Decide([later], null, [occupying], [orphan]).Rejection);
        Assert.Equal("CAPACITY_UNAVAILABLE", Decide([later], null, [occupying], []).Rejection);
        Assert.Equal("RESERVATION_QUOTA_CONFIGURATION_INVALID", Decide([later], -1, [occupying], []).Rejection);
    }

    [Fact]
    public void CategoryQuotaIgnoresOtherCategoriesButPhysicalResourceConflictStillApplies()
    {
        var car = Booking();
        car.ActiveClaimSlotId = A02;
        car.TargetSlotId = A02;
        var facts = new ReservationAvailabilityFacts([car], [], [], 1);
        var stay = new ReservationInterval(Time(11), Time(12));
        Assert.Equal(0, Read(facts, Time(7), stay: stay).BookableCount);
        Assert.Equal(1, Read(facts, Time(7), stay: stay, category: "MOTORCYCLE", bays: [new(A01, ["MOTORCYCLE"], true, true)]).BookableCount);
        car.ActiveClaimSlotId = A01;
        car.TargetSlotId = A01;
        Assert.Equal(0, Read(facts, Time(7), stay: stay, category: "MOTORCYCLE", bays: [new(A01, ["MOTORCYCLE"], true, true)]).BookableCount);
        Assert.Throws<OperationCanceledException>(() => facts.Calculate(new(AvailabilityEvaluationPurpose.Current, "CAR", Time(7), Time(7), null),
            Bays, AvailabilityCoverage.Complete, new CancellationToken(true)));
    }

    [Fact]
    public void WrongLocationWithoutAssignmentStopsFencingAtRollingHorizon()
    {
        var booking = new CapacityDemand(Guid.NewGuid(), A01, Time(7), Time(14), Status: "PARKING");
        var visit = new CapacityVisit(Guid.NewGuid(), booking.Id, A02, Time(7));
        AvailabilityDecision Check(Guid bay, DateTimeOffset evaluated, DateTimeOffset start) =>
            ReservationAvailability.Evaluate(new(Guid.NewGuid(), bay, start, start.AddHours(1)),
                [booking], [visit], null, evaluated, TimeSpan.FromHours(4));
        foreach (var bay in new[] { A01, A02 })
            Assert.Equal("OCCUPANCY_RECONCILIATION_REQUIRED", Check(bay, Time(8), Time(11, 59)).Rejection);
        Assert.Equal("SLOT_TIME_CONFLICT", Check(A01, Time(8), Time(12)).Rejection);
        Assert.True(Check(A02, Time(8), Time(12)).Allowed);
        Assert.Equal("OCCUPANCY_RECONCILIATION_REQUIRED", Check(A02, Time(12), Time(12)).Rejection);
        Assert.True(Check(A02, Time(12), Time(16)).Allowed);
        var forecast = ReservationAvailability.Calculate(new(AvailabilityEvaluationPurpose.FuturePoint, "CAR", Time(8), Time(12), TimeSpan.FromHours(4)),
            Bays, [booking], [visit], [], null, AvailabilityCoverage.Complete, default);
        Assert.True(forecast.Resources[1].ActuallyOccupied);
        Assert.False(forecast.Resources[1].OccupiedAtTarget);
        Assert.False(forecast.Resources[1].EffectiveAllocation);
    }

    [Theory]
    [InlineData(11, 59)]
    [InlineData(12, 0)]
    [InlineData(12, 30)]
    [InlineData(12, 59)]
    [InlineData(13, 0)]
    public void OccupiedAllocationTailMustAgreeWithItsOpenSessionIdentity(int hour, int minute)
    {
        var booking = Booking("PARKING", start: Time(7), end: Time(12));
        var visit = new ParkingSessionRow { Id = Guid.NewGuid(), ReservationId = booking.Id,
            CurrentSlotId = A02, VehicleType = "CAR", EntryTime = Time(7), LocationScannedAt = Time(7, 5) };
        var assignment = new SlotAllocationRow { Id = Guid.NewGuid(), ReservationId = booking.Id,
            ParkingSessionId = visit.Id, SlotId = A02, AllocationStatus = "OCCUPIED",
            AllocatedStartTime = Time(7), AllocatedEndTime = Time(13) };
        var facts = new ReservationAvailabilityFacts([booking], [visit], [assignment], null);
        var at = Time(hour, minute);
        var active = at < assignment.AllocatedEndTime;
        foreach (var matching in new[] { true, false })
        {
            assignment.ParkingSessionId = matching ? visit.Id : Guid.NewGuid();
            var result = Read(facts, Time(8), point: at);
            var bay = result.Resources[1];
            Assert.True(bay.ActuallyOccupied);
            Assert.Equal(at < Time(12), bay.OccupiedAtTarget);
            Assert.Equal(active, bay.EffectiveAllocation);
            Assert.Equal(active && !matching, bay.RequiresReconciliation);
            if (active && !matching)
                Assert.Null(result.GenerallyAvailableCount);
            else
                Assert.Equal(active ? 1 : 2, result.GenerallyAvailableCount);

            var allocation = new CapacityAllocation(A02, assignment.AllocatedStartTime, assignment.AllocatedEndTime,
                "OCCUPIED", booking.Id, assignment.ParkingSessionId, matching ? visit.LocationScannedAt : null);
            var demand = new CapacityDemand(booking.Id, booking.ActiveClaimSlotId, Time(7), Time(12),
                Allocations: [allocation], TargetSlot: booking.TargetSlotId, Status: "PARKING");
            var occupant = new CapacityVisit(visit.Id, booking.Id, A02, visit.EntryTime,
                Allocations: matching ? [allocation] : []);
            var guard = ReservationAvailability.Evaluate(new(Guid.NewGuid(), A02, at, at.AddMinutes(1)),
                [demand], [occupant], null, Time(8), TimeSpan.FromHours(4));
            Assert.Equal(active ? (matching ? "SLOT_TIME_CONFLICT" : "OCCUPANCY_RECONCILIATION_REQUIRED") : null,
                guard.Rejection);
        }
    }
}
