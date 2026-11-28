namespace SmartParking.OperationService.Domain.Reservations;

// Point facts are evaluated at TargetAt (the start for a stay). Compatibility covers the whole stay.
public sealed record ResourceAvailability(Guid SlotId, bool ActuallyOccupied, bool? OccupiedAtTarget,
    bool CommercialCommitment, bool UnpaidCommitment, bool? AdvanceProtection, bool EffectiveAllocation,
    bool FixedBackup, bool? Eligible, bool RequiresReconciliation, string? Overlay, bool? GenerallyAvailable, bool? IntervalCompatible);
