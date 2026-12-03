namespace SmartParking.FacilityService.Application.Availability;

/// <summary>
/// Authoritative private .3b site availability attached to Operator operational-layout responses.
/// </summary>
public sealed record OperationalLayoutPrivateAvailabilityDto(
    ResourceAvailabilityBinding Binding,
    bool PointComplete,
    bool StayComplete,
    bool VisibleComplete,
    ResourceAvailabilityMeasure G,
    ResourceAvailabilityMeasure W,
    ResourceAvailabilityMeasure B,
    string Outcome,
    string? Reason,
    string ViewGeneration);
