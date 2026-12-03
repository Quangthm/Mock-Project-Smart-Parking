namespace SmartParking.OperationService.Domain.Incidents;

public static class ConflictRecoveryAction
{
    public const string AssignAlternative = "ASSIGN_ALTERNATIVE";
    public const string EscalateFacilityFailure = "ESCALATE_FACILITY_FAILURE";
    public const string RecordTiePending = "RECORD_TIE_PENDING";

    public static bool IsValid(string? value) =>
        value is AssignAlternative or EscalateFacilityFailure or RecordTiePending;
}
