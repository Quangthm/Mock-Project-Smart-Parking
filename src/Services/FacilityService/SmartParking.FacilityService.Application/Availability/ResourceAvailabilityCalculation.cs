namespace SmartParking.FacilityService.Application.Availability;

/// <summary>
/// Exact 9-key per-slot calculation object returned by Operations .3b for calculated CAR members.
/// </summary>
public sealed record ResourceAvailabilityCalculation(
    bool? CommercialCommitment,
    bool? UnpaidCommitment,
    bool? AdvanceProtection,
    bool? EffectiveAllocation,
    bool? FixedBackup,
    bool? EligibleAtPoint,
    string? Overlay,
    bool? GenerallyAvailable,
    bool? IntervalCompatible);
