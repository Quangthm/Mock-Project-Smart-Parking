namespace SmartParking.FacilityService.Application.Availability;

/// <summary>
/// Supported evaluation modes for Operations' private .3b resource availability endpoint.
/// </summary>
public enum ResourceAvailabilityEvaluationMode
{
    Current,
    FuturePoint,
    Interval
}
