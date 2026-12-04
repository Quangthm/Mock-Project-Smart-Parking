namespace SmartParking.FacilityService.Application.Availability;

/// <summary>
/// Exact 4-key request contract for Operations' published .3b endpoint.
/// </summary>
public sealed record ResourceAvailabilityReadRequest(
    ResourceAvailabilityBinding Binding,
    DateTimeOffset StructuralObservedAt,
    RegisteredAvailabilityPopulation Registered,
    VisibleAvailabilityPopulation Visible);
