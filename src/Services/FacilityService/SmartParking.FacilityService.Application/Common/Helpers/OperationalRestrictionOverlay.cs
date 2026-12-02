using SmartParking.FacilityService.Application.DTOs;
using SmartParking.FacilityService.Domain;

namespace SmartParking.FacilityService.Application.Common.Helpers;

// Pure projection of live emergency restrictions onto the operator layout.
// A restriction hides capacity immediately; occupied, administrative UNAVAILABLE,
// and UNKNOWN slots keep their physical state while becoming unbookable.
public sealed class OperationalRestrictionOverlay
{
    private const int MaxDepth = 64;

    private readonly IReadOnlyList<EmergencyRestriction> _restrictions;
    private readonly IReadOnlyDictionary<Guid, Guid?> _unitParents;
    private readonly DateTime _now;

    public OperationalRestrictionOverlay(
        IReadOnlyList<EmergencyRestriction> restrictions,
        DateTime now,
        IReadOnlyDictionary<Guid, Guid?> unitParents)
    {
        _restrictions = restrictions;
        _now = EnsureUtc(now);
        _unitParents = unitParents;
    }

    // Applies the restriction overlay to a projected slot. Returns the slot unchanged
    // when no live restriction covers it, and preserves OCCUPIED, administrative
    // UNAVAILABLE, and UNKNOWN states while setting IsBookable = false.
    public SlotVisualStateDto Apply(SlotVisualStateDto slot, Guid slotUnitId)
    {
        if (Find(slot.SlotId, slotUnitId) is not { } restriction) return slot;
        if (slot.PhysicalState is PhysicalState.OCCUPIED or PhysicalState.UNAVAILABLE or PhysicalState.UNKNOWN)
            return slot with { IsBookable = false };

        return slot with
        {
            PhysicalState = restriction.Mode == EmergencyRestrictionRules.ForcedMaintenanceMode
                ? PhysicalState.MAINTENANCE
                : PhysicalState.UNAVAILABLE,
            IsBookable = false,
        };
    }

    public bool IsBlocked(Guid slotId, Guid slotUnitId) => Find(slotId, slotUnitId) is not null;

    private EmergencyRestriction? Find(Guid slotId, Guid slotUnitId)
        => _restrictions.FirstOrDefault(restriction => IsLive(restriction) && Covers(restriction, slotId, slotUnitId));

    private bool IsLive(EmergencyRestriction restriction)
        => restriction.ReleasedAt is null
            && (restriction.EffectiveUntil is null || restriction.EffectiveUntil > restriction.EffectiveFrom)
            && restriction.EffectiveFrom.UtcDateTime <= _now
            && (restriction.EffectiveUntil is not { } until || until.UtcDateTime > _now);

    private bool Covers(EmergencyRestriction restriction, Guid slotId, Guid slotUnitId)
    {
        if (restriction.Scope == EmergencyRestrictionRules.SiteScope)
            return restriction.UnitId is null && restriction.SlotId is null;
        if (restriction.Scope == EmergencyRestrictionRules.SlotScope)
            return restriction.SlotId is { } scopedSlot && scopedSlot == slotId;
        if (restriction.Scope != EmergencyRestrictionRules.UnitScope) return false;
        return restriction.SlotId is null && restriction.UnitId is { } unit && IsInSubtree(slotUnitId, unit);
    }

    private bool IsInSubtree(Guid unitId, Guid ancestorId)
    {
        var visited = new HashSet<Guid>();
        var current = unitId;
        for (var depth = 0; depth < MaxDepth; depth++)
        {
            if (current == ancestorId) return true;
            if (!visited.Add(current)) return false;
            if (!_unitParents.TryGetValue(current, out var parent) || parent is not { } next) return false;
            current = next;
        }
        return false;
    }

    private static DateTime EnsureUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };
}