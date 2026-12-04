namespace SmartParking.OperationService.Domain.Incidents;

public static class IncidentType
{
    public const string WrongSlot = "WRONG_SLOT";
    public const string LostTicket = "LOST_TICKET";
    public const string UnknownSlotState = "UNKNOWN_SLOT_STATE";
    public const string CheckoutMismatch = "CHECKOUT_MISMATCH";
    public const string ReservationConflict = "RESERVATION_CONFLICT";
    public const string OutageReconciliation = "OUTAGE_RECONCILIATION";
    public const string Other = "OTHER";

    public static bool IsValid(string? value) =>
        value is WrongSlot or LostTicket or UnknownSlotState or CheckoutMismatch
            or ReservationConflict or OutageReconciliation or Other;
}
