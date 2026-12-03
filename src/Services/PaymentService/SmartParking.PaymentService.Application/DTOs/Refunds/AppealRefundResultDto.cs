namespace SmartParking.PaymentService.Application.DTOs.Refunds;

public sealed record AppealRefundResultDto(
    Guid RefundRequestId,
    Guid PaymentOrderId,
    string Status,
    decimal Amount,
    DateTimeOffset CreatedAt,
    bool IsReplayed = false);
