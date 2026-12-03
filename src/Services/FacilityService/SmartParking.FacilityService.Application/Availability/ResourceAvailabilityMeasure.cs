namespace SmartParking.FacilityService.Application.Availability;

/// <summary>
/// Site-wide certified availability measure returned by Operations .3b.
/// </summary>
public sealed record ResourceAvailabilityMeasure(
    string Quality,
    int? Exact,
    int? Minimum)
{
    public static ResourceAvailabilityMeasure Unknown => new("unknown", null, null);

    public static ResourceAvailabilityMeasure Inapplicable => new("inapplicable", null, null);
}
