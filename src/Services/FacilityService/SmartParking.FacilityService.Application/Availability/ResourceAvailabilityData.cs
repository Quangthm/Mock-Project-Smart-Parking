namespace SmartParking.FacilityService.Application.Availability;

/// <summary>
/// Success payload <c>data</c> from Operations' published .3b resource availability response.
/// </summary>
public sealed record ResourceAvailabilityData(
    ResourceAvailabilityBinding Binding,
    bool PointComplete,
    bool StayComplete,
    bool VisibleComplete,
    ResourceAvailabilityMeasure G,
    ResourceAvailabilityMeasure W,
    ResourceAvailabilityMeasure B,
    IReadOnlyList<ResourceAvailabilitySlotResult> Resources,
    string Outcome,
    string? Reason);
