namespace SmartParking.FacilityService.Application.Availability;

/// <summary>
/// Single visible 3D bay sent in <c>visible.resources</c>.
/// </summary>
public sealed record VisibleAvailabilityResource(
    Guid SlotId,
    string? VehicleType,
    bool? Eligible,
    bool? FixedBackup);
