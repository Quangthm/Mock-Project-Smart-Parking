namespace SmartParking.OperationService.Domain.Incidents;

public static class ViolationCategory
{
    public const string WrongSlotParking = "WRONG_SLOT_PARKING";
    public const string IdentityMismatch = "IDENTITY_MISMATCH";
    public const string OverstayObservation = "OVERSTAY_OBSERVATION";
    public const string Other = "OTHER";

    public static bool IsValid(string? value) =>
        value is WrongSlotParking or IdentityMismatch or OverstayObservation or Other;
}
