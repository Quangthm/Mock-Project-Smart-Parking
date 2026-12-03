namespace SmartParking.PaymentService.Application.Reservations;

public sealed record ReservationRefundStatusView(
    Guid ReservationId,
    Guid PaymentOrderId,
    string RefundOutcome,
    decimal VerifiedCollectedAmount,
    Guid? RefundRequestId,
    decimal? RefundAmount,
    string Currency,
    string? Reason,
    DateTimeOffset? UpdatedAt,
    string? ReconciliationNote);
