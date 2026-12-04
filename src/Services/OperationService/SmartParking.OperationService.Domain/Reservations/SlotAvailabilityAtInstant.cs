namespace SmartParking.OperationService.Domain.Reservations;

internal sealed class SlotAvailabilityAtInstant
{
    private const AvailabilityCoverage NamedReservationFacts = AvailabilityCoverage.Reservations | AvailabilityCoverage.Allocations;

    public HashSet<Guid> Claimed { get; } = [];
    public HashSet<Guid> Occupied { get; } = [];
    public HashSet<Guid> Uncertain { get; } = [];
    public HashSet<Guid> Commercial { get; } = [];
    public HashSet<Guid> Pending { get; } = [];
    public HashSet<Guid> Protected { get; } = [];
    public HashSet<Guid> ProtectionUnknown { get; } = [];
    public bool UnlocatedProtection { get; set; }
    public HashSet<Guid> Allocated { get; } = [];
    public HashSet<Guid> AllocationUnknown { get; } = [];
    public HashSet<Guid> ReservedAssignment { get; } = [];
    public HashSet<Guid> GuardOccupied { get; } = [];
    public int PossibleAdditionalQuotaUsage { get; set; }
    public int QuotaUsage { get; set; }
    public bool UnlocatedCommitment { get; set; }

    private bool? Occupation(Guid id, AvailabilityTarget target, DateTimeOffset at, AvailabilityCoverage coverage)
    {
        var forecast = target.Purpose == AvailabilityEvaluationPurpose.FuturePoint || at > target.EvaluatedAt;
        if (!coverage.HasFlag(AvailabilityCoverage.Visits)) return null;
        if (!Occupied.Contains(id)) return false;
        if (forecast && (target.OccupancyValidity is null || target.OccupancyValidity < TimeSpan.Zero)) return null;
        return true;
    }

    public ResourceOccupationObservation ProjectOccupation(Guid id, AvailabilityTarget target,
        bool actuallyOccupied, AvailabilityCoverage coverage) =>
        new(id, coverage.HasFlag(AvailabilityCoverage.Visits) ? actuallyOccupied : null,
            Occupation(id, target, target.TargetAt, coverage));

    public bool? Free(NamedCapacityResource resource, AvailabilityTarget target, DateTimeOffset at,
        bool wholeStay, AvailabilityCoverage coverage)
    {
        var id = resource.SlotId;
        var eligible = resource.Eligibility(target.IsInterval, wholeStay);
        var occupied = Occupation(id, target, at, coverage);
        if (eligible == false || occupied == true) return false;
        if (!coverage.HasFlag(AvailabilityCoverage.Operational))
            return coverage.HasFlag(NamedReservationFacts) && Commercial.Contains(id) ? false : null;
        if (Claimed.Contains(id)) return false;
        if (UnlocatedCommitment || Uncertain.Contains(id) || eligible is null || occupied is null) return null;
        return true;
    }

    public ResourceAvailability Project(NamedCapacityResource resource, AvailabilityTarget target,
        bool actuallyOccupied, bool? intervalCompatible, AvailabilityCoverage coverage)
    {
        var id = resource.SlotId;
        bool complete = coverage.HasFlag(AvailabilityCoverage.Operational);
        bool namedReservationKnown = coverage.HasFlag(NamedReservationFacts);
        bool disputed = Uncertain.Contains(id);
        bool? Present(HashSet<Guid> facts, bool unknown, bool sufficientForPresence = false)
        {
            if ((complete || sufficientForPresence) && facts.Contains(id)) return true;
            return complete && !unknown ? false : null;
        }
        bool? protection = Present(Protected, UnlocatedProtection || ProtectionUnknown.Contains(id) || disputed, namedReservationKnown);
        var general = Free(resource, target, target.TargetAt, false, coverage);
        if (protection == true) general = false;
        else if (protection is null && general == true) general = null;

        string? overlay = null;
        if (resource.FixedBackup == true) overlay = "BACKUP";
        else if (complete && !disputed)
        {
            if (ReservedAssignment.Contains(id) && resource.EligibleAtPoint == true) overlay = "RESERVED";
            else if (protection == true) overlay = "PROTECTED";
            else if (protection == false && !UnlocatedCommitment && !Commercial.Contains(id) && !Allocated.Contains(id)) overlay = "UNRESERVED";
        }
        var occupation = ProjectOccupation(id, target, actuallyOccupied, coverage);
        return new(id, occupation.ActuallyOccupied, occupation.OccupiedAtTarget,
            Present(Commercial, disputed || UnlocatedCommitment, namedReservationKnown),
            Present(Pending, disputed || UnlocatedCommitment), protection, Present(Allocated, AllocationUnknown.Contains(id)),
            resource.FixedBackup, resource.EligibleAtPoint, disputed, overlay, general, intervalCompatible);
    }

    // Preserve the SPARK-273 admission rejection precedence.
    public AvailabilityDecision ForSlot(Guid slot, int? quota)
    {
        if (Claimed.Contains(slot)) return new("SLOT_TIME_CONFLICT");
        if (quota is int limit && QuotaUsage > limit) return new("RESERVATION_QUOTA_EXCEEDED");
        if (Uncertain.Contains(slot)) return new("OCCUPANCY_RECONCILIATION_REQUIRED");
        if (GuardOccupied.Contains(slot)) return new("CAPACITY_UNAVAILABLE");
        return new(null);
    }
}
