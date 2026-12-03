namespace SmartParking.FacilityService.Application.Availability;

/// <summary>
/// Visible 3D bay population sent to Operations .3b.
/// </summary>
public sealed record VisibleAvailabilityPopulation(
    bool Complete,
    IReadOnlyList<VisibleAvailabilityResource> Resources);
