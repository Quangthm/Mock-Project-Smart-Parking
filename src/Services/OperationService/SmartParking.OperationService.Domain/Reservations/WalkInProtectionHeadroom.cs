namespace SmartParking.OperationService.Domain.Reservations;

// Request-local accounting at the actual evaluation instant for named CAR inventory.
internal sealed class WalkInProtectionHeadroom
{
    private readonly HashSet<Guid> ordinary;
    private readonly HashSet<Guid> affected = [];
    private readonly HashSet<Guid> unresolvedAdmissions = [];
    private readonly HashSet<Guid> representedBays = [];
    private readonly Dictionary<Guid, List<CapacityDemand>> claimsByBay = [];
    private readonly HashSet<Guid> uncertainClaims = [];
    private int independentAdmissions;
    private int possiblyUnrepresented;
    private bool ambiguous;
    private bool missingOwner;

    public WalkInProtectionHeadroom(IReadOnlyCollection<NamedCapacityResource> candidates,
        IReadOnlyList<CapacityVisit> visits, IReadOnlyList<CapacityDemand> bookings, DateTimeOffset at)
    {
        ordinary = candidates.Where(r => r.Eligibility(false, false) == true).Select(r => r.SlotId).ToHashSet();
        var owners = bookings.Select(b => b.Id).ToHashSet();
        // Conflicting physical reports on one bay still block that bay. Additional
        // independent admissions there may lack a separately represented ordinary unit.
        foreach (var group in visits.Where(v => v.Slot.HasValue).GroupBy(v => v.Slot))
        {
            if (group.Count() <= 1) continue;
            var disputed = group.Count(v => v.Category != "MOTORCYCLE");
            possiblyUnrepresented += disputed;
            ambiguous |= disputed > 0;
        }
        foreach (var visit in visits)
        {
            if (visit.Slot.HasValue || visit.Category == "MOTORCYCLE") continue;
            possiblyUnrepresented++;
            if (visit.ReservationId is Guid owner && !owners.Contains(owner)) missingOwner = true;
            if (visit.Category != "CAR" || visit.Allocations?.Any(a =>
                a.ActiveAt(at) && (a.Status == "OCCUPIED" || a.ReservationId != visit.ReservationId ||
                    a.SessionId != visit.Id || !visit.ReservationId.HasValue)) == true)
                ambiguous = true;
            else if (visit.ReservationId.HasValue) unresolvedAdmissions.Add(visit.Id);
            else independentAdmissions++;
        }
    }

    public void ObserveUnrepresentedVisit(CapacityVisit visit)
    {
        if (unresolvedAdmissions.Remove(visit.Id)) independentAdmissions++;
    }

    public void MissingLocation(Guid owner) => uncertainClaims.Add(owner);

    public void ObserveClaim(Guid slot, CapacityDemand booking, CapacityVisit? linkedVisit, bool inconsistent,
        bool independentOccupant, bool? protection)
    {
        if (booking.Category != "CAR")
        {
            if (ordinary.Contains(slot) || booking.Category != "MOTORCYCLE") uncertainClaims.Add(booking.Id);
            return;
        }
        if (inconsistent || !ordinary.Contains(slot))
        {
            uncertainClaims.Add(booking.Id);
            return;
        }

        if (!claimsByBay.TryGetValue(slot, out var claims)) claimsByBay.Add(slot, claims = []);
        claims.Add(booking);
        if (independentOccupant && protection is null) uncertainClaims.Add(booking.Id);
        if (independentOccupant && protection == true) affected.Add(slot);

        // A linked unlocated entrant may already consume the named entitlement or its
        // recovery headroom. Require a distinct, evidenced unit before removing it from U.
        if (linkedVisit is { Slot: null } && (protection == true || !independentOccupant) &&
            representedBays.Add(slot))
            unresolvedAdmissions.Remove(linkedVisit.Id);
    }

    public AvailabilityMeasure Count(AvailabilityMeasure general, HashSet<Guid> uncertainSlots,
        AvailabilityCoverage coverage, IReadOnlyList<CapacityAllocation> unresolved, DateTimeOffset point)
    {
        if (missingOwner || general.Minimum is not int minimum ||
            !coverage.HasFlag(AvailabilityCoverage.Operational | AvailabilityCoverage.Admissions))
            return AvailabilityMeasure.Unknown;

        // Each unresolved pin can carry at most one owner obligation. Its two appearances
        // on a linked visit and reservation never add two recovery units on the exact path.
        foreach (var pin in unresolved.Where(a => a.ActiveAt(point)))
        {
            if (pin.ReservationId is not Guid owner || owner == Guid.Empty) return AvailabilityMeasure.Unknown;
            uncertainClaims.Add(owner);
        }
        foreach (var (bay, claims) in claimsByBay)
        {
            bool disputed = uncertainSlots.Contains(bay);
            DateTimeOffset? previousEnd = null;
            foreach (var claim in claims.OrderBy(c => c.Start))
            {
                disputed |= previousEnd > claim.Start;
                previousEnd = claim.End;
            }
            if (disputed) uncertainClaims.UnionWith(claims.Select(c => c.Id));
        }

        if (!ambiguous && unresolvedAdmissions.Count == 0 && uncertainClaims.Count == 0)
        {
            int result = minimum - affected.Count - independentAdmissions;
            return general.Exact.HasValue ? AvailabilityMeasure.Known(result) : AvailabilityMeasure.AtLeast(result);
        }

        // At most one additional ordinary unit per disputed entitlement and one per
        // possibly independent admission. Correlations can make this bound loose.
        return AvailabilityMeasure.AtLeast(minimum - affected.Count - uncertainClaims.Count - possiblyUnrepresented);
    }
}
