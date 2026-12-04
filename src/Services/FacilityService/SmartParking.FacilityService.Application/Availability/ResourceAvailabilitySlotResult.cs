namespace SmartParking.FacilityService.Application.Availability;

/// <summary>
/// Per-slot result row returned by Operations .3b.
/// </summary>
public sealed record ResourceAvailabilitySlotResult(
    Guid SlotId,
    bool? ActuallyOccupied,
    bool? OccupiedAtTarget,
    ResourceAvailabilityCalculation? Calculation);
