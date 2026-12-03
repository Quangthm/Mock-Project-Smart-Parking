namespace SmartParking.FacilityService.Application.Availability;

/// <summary>
/// Unfiltered registered CAR slot population sent to Operations .3b.
/// </summary>
public sealed record RegisteredAvailabilityPopulation(
    bool PointComplete,
    bool StayComplete,
    IReadOnlyList<RegisteredAvailabilityResource> Resources);
