namespace SmartParking.OperationService.Domain.Incidents;

public static class IncidentStatus
{
    public const string Reported = "REPORTED";
    public const string InReview = "IN_REVIEW";
    public const string Resolved = "RESOLVED";
    public const string Closed = "CLOSED";

    public static bool IsValid(string? value) =>
        value is Reported or InReview or Resolved or Closed;
}
