namespace SmartParking.FacilityService.Application.Availability;

/// <summary>
/// Canonical .3b ApiErrors codes (no invented aliases).
/// </summary>
public static class ResourceAvailabilityErrorCode
{
    public const string ValidationFailed = "VALIDATION_FAILED";
    public const string Unauthenticated = "UNAUTHENTICATED";
    public const string Forbidden = "FORBIDDEN";
    public const string RequestTooLarge = "REQUEST_TOO_LARGE";
    public const string RateLimited = "RATE_LIMITED";
    public const string DependencyUnavailable = "DEPENDENCY_UNAVAILABLE";
    public const string DependencyTimeout = "DEPENDENCY_TIMEOUT";

    public static bool IsCanonical(int statusCode, string? code) => (statusCode, code) switch
    {
        (400, ValidationFailed) => true,
        (401, Unauthenticated) => true,
        (403, Forbidden) => true,
        (413, RequestTooLarge) => true,
        (429, RateLimited) => true,
        (503, DependencyUnavailable) => true,
        (504, DependencyTimeout) => true,
        _ => false
    };
}
