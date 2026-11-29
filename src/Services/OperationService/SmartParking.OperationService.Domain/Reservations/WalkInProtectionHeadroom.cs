namespace SmartParking.OperationService.Domain.Reservations;

// Request-local accounting at the actual evaluation instant for named CAR inventory.
internal sealed class WalkInProtectionHeadroom
{
    private readonly HashSet<Guid> ordinary;
    private readonly HashSet<Guid> affected = [];
    private readonly HashSet<Guid> unresolvedAdmissions = [];
    private readonly HashSet<Guid> representedBays = [];
    private readonly Dictionary<Guid, List<CapacityDemand>> claimsByBay = [];
    private int independentAdmissions;
    private bool indeterminate;

    public WalkInProtectionHeadroom(IReadOnlyCollection<NamedCapacityResource> candidates,
        IReadOnlyList<CapacityVisit> visits, DateTimeOffset at)
    {
        ordinary = candidates.Where(r => r.Eligible == true && !r.FixedBackup).Select(r => r.SlotId).ToHashSet();
        indeterminate = candidates.Any(r => r.CompatibleCategories.Any(category => category != "CAR"));
        var ids = new HashSet<Guid>();
        foreach (var visit in visits)
        {
            if (visit.Id == Guid.Empty || !ids.Add(visit.Id)) indeterminate = true;
            if (visit.Slot.HasValue || visit.Category == "MOTORCYCLE") continue;
            if (visit.Category != "CAR" || visit.Allocations?.Any(a =>
                a.ActiveAt(at) && (a.Status == "OCCUPIED" || a.ReservationId != visit.ReservationId ||
                    a.SessionId != visit.Id || !visit.ReservationId.HasValue)) == true)
                indeterminate = true;
            else if (visit.ReservationId.HasValue) unresolvedAdmissions.Add(visit.Id);
            else independentAdmissions++;
        }
    }

    public void ObserveUnrepresentedVisit(CapacityVisit visit)
    {
        if (unresolvedAdmissions.Remove(visit.Id)) independentAdmissions++;
    }

    public void MissingLocation() => indeterminate = true;

    public void ObserveClaim(Guid slot, CapacityDemand booking, CapacityVisit? linkedVisit, bool inconsistent,
        bool independentOccupant, bool? protection)
    {
        if (booking.Category != "CAR")
        {
            if (ordinary.Contains(slot)) indeterminate = true;
            return;
        }
        if (inconsistent || !ordinary.Contains(slot))
        {
            indeterminate = true;
            return;
        }

        if (!claimsByBay.TryGetValue(slot, out var claims)) claimsByBay.Add(slot, claims = []);
        claims.Add(booking);
        if (independentOccupant && protection is null) indeterminate = true;
        if (independentOccupant && protection == true) affected.Add(slot);

        // A linked unlocated entrant may already consume the named entitlement or its
        // recovery headroom. Require a distinct, evidenced unit before removing it from U.
        if (linkedVisit is { Slot: null } && (protection == true || !independentOccupant) &&
            representedBays.Add(slot))
            unresolvedAdmissions.Remove(linkedVisit.Id);
    }

    public int? Count(int? distinct, HashSet<Guid> uncertainSlots)
    {
        if (distinct is null || indeterminate || unresolvedAdmissions.Count != 0 ||
            affected.Overlaps(uncertainSlots)) return null;
        foreach (var claims in claimsByBay.Values)
        {
            if (claims.Count < 2) continue;
            DateTimeOffset? previousEnd = null;
            foreach (var claim in claims.OrderBy(c => c.Start))
            {
                if (previousEnd > claim.Start) return null;
                previousEnd = claim.End;
            }
        }
        return distinct - affected.Count - independentAdmissions;
    }
}
