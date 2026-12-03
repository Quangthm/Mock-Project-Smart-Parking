namespace SmartParking.OperationService.Domain.Incidents;

public static class SlotOverrideCondition
{
    public const string AllocationConflict = "ALLOCATION_CONFLICT";
    public const string UnknownSlotRecovery = "UNKNOWN_SLOT_RECOVERY";
    public const string EmergencyCorrection = "EMERGENCY_CORRECTION";
    public const string GateMismatchRecovery = "GATE_MISMATCH_RECOVERY";

    public static bool IsValid(string? value) =>
        value is AllocationConflict or UnknownSlotRecovery or EmergencyCorrection or GateMismatchRecovery;
}
