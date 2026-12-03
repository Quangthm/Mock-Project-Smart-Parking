namespace SmartParking.FacilityService.Application.Availability;

/// <summary>
/// Single registered CAR slot structural fact sent in <c>registered.resources</c>.
/// </summary>
public sealed record RegisteredAvailabilityResource(
    Guid SlotId,
    bool? EligibleAtPoint,
    bool? EligibleThroughoutStay,
    bool? FixedBackup);
