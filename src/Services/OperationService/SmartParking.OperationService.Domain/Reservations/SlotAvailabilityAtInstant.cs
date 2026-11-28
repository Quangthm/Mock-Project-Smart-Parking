namespace SmartParking.OperationService.Domain.Reservations;

internal sealed class SlotAvailabilityAtInstant
{
    public HashSet<Guid> Claimed { get; } = [];
    public HashSet<Guid> Occupied { get; } = [];
    public HashSet<Guid> Uncertain { get; } = [];
    public HashSet<Guid> Commercial { get; } = [];
    public HashSet<Guid> Pending { get; } = [];
    public HashSet<Guid> Protected { get; } = [];
    public HashSet<Guid> ProtectionUnknown { get; } = [];
    public bool UnlocatedProtection { get; set; }
    public HashSet<Guid> Allocated { get; } = [];
    public HashSet<Guid> ReservedAssignment { get; } = [];
    public HashSet<Guid> GuardOccupied { get; } = [];
    public bool UncertainQuotaUsage { get; set; }
    public int QuotaUsage { get; set; }
    public bool UnlocatedCommitment { get; set; }

    private bool? OccupiedAtTarget(Guid id, AvailabilityTarget target, DateTimeOffset at)
    {
        if (!Occupied.Contains(id)) return false;
        if (at > target.EvaluatedAt && (target.OccupancyValidity is null || target.OccupancyValidity < TimeSpan.Zero))
            return null;
        return true;
    }

    public bool? FreeForStay(NamedCapacityResource resource, AvailabilityTarget target, DateTimeOffset at)
    {
        var id = resource.SlotId;
        if (resource.FixedBackup || resource.Eligible == false) return false;
        if (UnlocatedCommitment || Uncertain.Contains(id)) return null;
        if (Claimed.Contains(id)) return false;
        var occupied = OccupiedAtTarget(id, target, at);
        if (occupied == true) return false;
        return resource.Eligible is null || occupied is null ? null : true;
    }

    public ResourceAvailability Project(NamedCapacityResource resource, AvailabilityTarget target,
        bool actuallyOccupied, bool? intervalCompatible)
    {
        var id = resource.SlotId;
        bool? protection = Protected.Contains(id) ? true :
            UnlocatedProtection || ProtectionUnknown.Contains(id) ? null : false;
        var general = FreeForStay(resource, target, target.TargetAt);
        if (protection == true) general = false;
        else if (protection is null && general == true) general = null;

        string? overlay = null;
        if (!Uncertain.Contains(id))
        {
            if (resource.FixedBackup) overlay = "BACKUP";
            else if (ReservedAssignment.Contains(id) && resource.Eligible == true) overlay = "RESERVED";
            else if (protection == true) overlay = "PROTECTED";
            // A booked interval alone does not establish a usable assignment or a lifecycle transition.
            else if (protection == false && !Commercial.Contains(id) && !Allocated.Contains(id)) overlay = "UNRESERVED";
        }
        return new(id, actuallyOccupied, OccupiedAtTarget(id, target, target.TargetAt), Commercial.Contains(id),
            Pending.Contains(id), protection, Allocated.Contains(id), resource.FixedBackup, resource.Eligible,
            Uncertain.Contains(id), overlay, general, intervalCompatible);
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
