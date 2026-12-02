using SmartParking.OperationService.Domain.Entities;
using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.OperationService.Application.Reservations;

public sealed record ReservationAvailabilityFacts(IReadOnlyList<ReservationRow> Reservations,
    IReadOnlyList<ParkingSessionRow> Sessions, IReadOnlyList<SlotAllocationRow> Allocations,
    int? MaxReservationQuota)
{
    public IReadOnlyDictionary<Guid, TimeSpan?>? AcceptedProtectionWindows { get; init; }

    internal AvailabilityDecision EvaluateReservation(ReservationRow proposed, DateTimeOffset evaluatedAt,
        TimeSpan projection, CancellationToken ct)
    {
        var (commitments, visits, unresolved, proposal) = BuildInputs(proposed.VehicleType, proposed);
        return ReservationAvailability.Evaluate(proposal!, commitments, visits,
            MaxReservationQuota, evaluatedAt, projection, unresolved, ct);
    }

    internal AvailabilityDecision EvaluatePhysical(Guid slotId, ParkingSessionRow arrivingSession, DateTimeOffset evaluatedAt)
    {
        var (commitments, visits, unresolved, _) = BuildInputs(null, null);
        // Reserved scans already established their own assignment. Check competing commitments and visits.
        return ReservationAvailability.EvaluatePhysicalOccupancy(slotId, evaluatedAt,
            commitments.Where(commitment => commitment.Id != arrivingSession.ReservationId).ToArray(),
            visits.Where(visit => visit.Id != arrivingSession.Id).ToArray(), unresolved);
    }

    private static bool DistinctFactIds(IEnumerable<Guid> ids)
    {
        var seen = new HashSet<Guid>();
        return ids.All(id => id != Guid.Empty && seen.Add(id));
    }

    public static bool ValidVisitPopulation(IReadOnlyList<ParkingSessionRow> rows, DateTimeOffset at) =>
        rows.Count <= ReservationAvailability.AdvisoryFactLimit && DistinctFactIds(rows.Select(v => v.Id)) &&
        rows.All(v => v.EntryTime <= at && v.CurrentSlotId != Guid.Empty);

    public static bool ValidReservationPopulation(IReadOnlyList<ReservationRow> rows) =>
        rows.Count <= ReservationAvailability.AdvisoryFactLimit && DistinctFactIds(rows.Select(r => r.Id)) &&
        rows.All(r => r.ExpectedStartTime < (r.ClaimEndTime ?? r.ExpectedEndTime) &&
            r.TargetSlotId != Guid.Empty && r.ActiveClaimSlotId != Guid.Empty);

    public static bool ValidAllocationPopulation(IReadOnlyList<SlotAllocationRow> rows) =>
        rows.Count <= ReservationAvailability.AdvisoryFactLimit && DistinctFactIds(rows.Select(a => a.Id)) &&
        rows.All(a => a.SlotId != Guid.Empty && a.AllocatedStartTime < a.AllocatedEndTime);

    public AvailabilityCalculation Calculate(AvailabilityTarget target, IReadOnlyCollection<NamedCapacityResource> resources,
        AvailabilityCoverage coverage, CancellationToken ct, IEnumerable<Guid>? visibleSlotIds = null)
    {
        ct.ThrowIfCancellationRequested();
        if (!ValidVisitPopulation(Sessions, target.EvaluatedAt))
            coverage &= ~(AvailabilityCoverage.Visits | AvailabilityCoverage.Admissions);
        if (!ValidReservationPopulation(Reservations)) coverage &= ~AvailabilityCoverage.Reservations;
        if (!ValidAllocationPopulation(Allocations)) coverage &= ~AvailabilityCoverage.Allocations;
        if (coverage.HasFlag(AvailabilityCoverage.Visits) && Sessions.Any(s => s.ExitTime is null && s.CurrentSlotId is null && s.VehicleType == target.VehicleType &&
            s.SessionStatus is not ("ACTIVE" or "PENDING_PAYMENT" or "OVERSTAYED")))
            coverage &= ~AvailabilityCoverage.Admissions;

        // Discard an uncertified family before building identity indexes. Other families
        // can still establish physical observations, a structural exclusion or a quota zero.
        var trusted = this with
        {
            Sessions = coverage.HasFlag(AvailabilityCoverage.Visits) ? Sessions : [],
            Reservations = coverage.HasFlag(AvailabilityCoverage.Reservations) ? Reservations : [],
            Allocations = coverage.HasFlag(AvailabilityCoverage.Allocations) ? Allocations : []
        };
        var (bookings, visits, unresolved, _) = trusted.BuildInputs(target.VehicleType, null, advisory: true);
        return ReservationAvailability.Calculate(target, resources, bookings, visits, unresolved,
            MaxReservationQuota, coverage, ct, visibleSlotIds);
    }

    private (CapacityDemand[] Commitments, CapacityVisit[] Visits, CapacityAllocation[] Unresolved, CapacityDemand? Proposal)
        BuildInputs(string? quotaCategory, ReservationRow? proposed, bool advisory = false)
    {
        var byReservation = Allocations.ToLookup(a => a.ReservationId);
        var bySession = Allocations.ToLookup(a => a.ParkingSessionId);
        var sessions = Sessions.Where(s => s.ExitTime is null).ToDictionary(s => s.Id);
        CapacityAllocation Interval(SlotAllocationRow allocation)
        {
            var observed = allocation.ParkingSessionId is Guid id && sessions.TryGetValue(id, out var session) &&
                session.ReservationId == allocation.ReservationId && session.CurrentSlotId == allocation.SlotId
                    ? session.LocationScannedAt : null;
            return new(allocation.SlotId, allocation.AllocatedStartTime, allocation.AllocatedEndTime,
                allocation.AllocationStatus, allocation.ReservationId, allocation.ParkingSessionId, observed);
        }

        TimeSpan? Protection(ReservationRow row)
        {
            if (!advisory) return null;
            return AcceptedProtectionWindows is null ? AcceptedProtectionEvidence.Read(row.AcceptedOperationalPolicySnapshot).Window
                : AcceptedProtectionWindows.GetValueOrDefault(row.Id);
        }

        CapacityDemand Demand(ReservationRow row) => new(row.Id, row.ActiveClaimSlotId,
            row.ExpectedStartTime, row.ClaimEndTime ?? row.ExpectedEndTime,
            row.VehicleType == quotaCategory, row.VehicleType, byReservation[row.Id].Select(Interval).ToArray(),
            row.TargetSlotId, row.Status, Protection(row),
            row.HoldExpiresAt, row.CreatedAt);
        var commitments = Reservations.Select(Demand).ToArray();
        var visits = sessions.Values.Select(s => new CapacityVisit(s.Id, s.ReservationId, s.CurrentSlotId, s.EntryTime,
            s.VehicleType, bySession[s.Id].Select(Interval).ToArray())).ToArray();
        var reservationIds = Reservations.Select(r => r.Id).ToHashSet();
        // A known session supplies physical location; it cannot attest a missing reservation owner.
        var unresolved = Allocations.Where(a =>
            !(a.ReservationId is Guid owner && reservationIds.Contains(owner)) &&
            (advisory && a.ReservationId.HasValue || !(a.ParkingSessionId is Guid id && sessions.ContainsKey(id)))).Select(Interval).ToArray();
        return (commitments, visits, unresolved, proposed is null ? null : Demand(proposed));
    }
}
