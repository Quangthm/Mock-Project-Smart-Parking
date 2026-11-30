namespace SmartParking.OperationService.Domain.Reservations;

// Point observations and whole-stay compatibility retain independent evidence.
public sealed record ResourceAvailability(Guid SlotId, bool? ActuallyOccupied, bool? OccupiedAtTarget,
    bool? CommercialCommitment, bool? UnpaidCommitment, bool? AdvanceProtection, bool? EffectiveAllocation,
    bool? FixedBackup, bool? Eligible, bool RequiresReconciliation, string? Overlay, bool? GenerallyAvailable, bool? IntervalCompatible);
