namespace SmartParking.FacilityService.Application.Availability;

/// <summary>
/// Authoritative private .3b per-slot availability attached to Operator slots via <c>SlotId</c>.
/// </summary>
public sealed record SlotPrivateAvailabilityDto(
    bool? ActuallyOccupied,
    bool? OccupiedAtTarget,
    ResourceAvailabilityCalculation? Calculation);
