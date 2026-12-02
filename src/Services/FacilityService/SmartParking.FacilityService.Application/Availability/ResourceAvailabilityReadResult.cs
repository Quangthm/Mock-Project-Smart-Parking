namespace SmartParking.FacilityService.Application.Availability;

/// <summary>
/// Result of invoking Operations' private .3b resource availability endpoint.
/// </summary>
public sealed record ResourceAvailabilityReadResult(
    bool IsSuccess,
    ResourceAvailabilityData? Data,
    int? StatusCode,
    string? ErrorCode,
    string? ErrorMessage,
    string? TraceId)
{
    public static ResourceAvailabilityReadResult Success(ResourceAvailabilityData data, string traceId) =>
        new(true, data, 200, null, null, traceId);

    public static ResourceAvailabilityReadResult Failure(
        int statusCode,
        string errorCode,
        string errorMessage,
        string? traceId = null) =>
        new(false, null, statusCode, errorCode, errorMessage, traceId);
}
