namespace SmartParking.OperationService.Domain.Reservations;

// Used only at the actual evaluation instant for current named-CAR discovery.
internal sealed class WalkInProtectionHeadroom(IReadOnlyCollection<NamedCapacityResource> candidates, bool hasUnlocatedVisit)
{
    private readonly HashSet<Guid> supplied = candidates.Select(r => r.SlotId).ToHashSet();
    private readonly HashSet<Guid> ordinary = candidates.Where(r => r.Eligible == true && !r.FixedBackup)
        .Select(r => r.SlotId).ToHashSet();
    private readonly HashSet<Guid> affected = [];
    private bool indeterminate = hasUnlocatedVisit;

    public void MissingLocation() => indeterminate = true;

    public void Observe(Guid slot, bool? protection, bool sameCategory, bool independentOccupant, bool inconsistent)
    {
        // Discovery supplies eligible candidates only. A protected CAR bay outside that
        // snapshot lacks reconciled physical evidence for the headroom decision.
        if (!supplied.Contains(slot))
        {
            if (sameCategory) indeterminate = true;
            return;
        }
        if (!independentOccupant && !inconsistent) return;
        if (inconsistent || protection is null || !sameCategory || !ordinary.Contains(slot))
        {
            indeterminate = true;
            return;
        }

        // One independently affected ordinary bay establishes at least one deduction.
        // The policy for multiple unfulfilled protections on that same bay is unresolved.
        if (!affected.Add(slot)) indeterminate = true;
    }

    public int? Count(int? distinct, HashSet<Guid> uncertainSlots)
    {
        if (distinct is not int available) return null;
        // Later claims can reveal a contradictory allocation on a bay seen earlier.
        var certainDeductions = affected.Count(slot => !uncertainSlots.Contains(slot));
        if (available <= certainDeductions) return 0;
        return indeterminate || certainDeductions != affected.Count ? null : available - certainDeductions;
    }
}
