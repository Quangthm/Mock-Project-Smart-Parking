namespace SmartParking.OperationService.Domain.Incidents;

public static class ViolationStatus
{
    public const string Suspected = "SUSPECTED";
    public const string InReview = "IN_REVIEW";
    public const string Confirmed = "CONFIRMED";
    public const string Dismissed = "DISMISSED";

    public static bool IsValid(string? value) =>
        value is Suspected or InReview or Confirmed or Dismissed;
}
