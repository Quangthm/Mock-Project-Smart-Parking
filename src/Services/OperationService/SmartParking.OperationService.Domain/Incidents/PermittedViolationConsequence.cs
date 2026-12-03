namespace SmartParking.OperationService.Domain.Incidents;

public static class PermittedViolationConsequence
{
    public const string None = "NONE";
    public const string AssistanceProvided = "ASSISTANCE_PROVIDED";
    public const string DocumentedCorrection = "DOCUMENTED_CORRECTION";
    public const string PublishedObligationApplied = "PUBLISHED_OBLIGATION_APPLIED";

    public static bool IsValid(string? value) =>
        value is None or AssistanceProvided or DocumentedCorrection or PublishedObligationApplied;
}
