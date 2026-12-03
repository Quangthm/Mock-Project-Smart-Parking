namespace SmartParking.OperationService.Application.Common.Interfaces.Services;

public sealed record AppealRefundCreationResult(
    Guid RefundRequestId,
    Guid PaymentOrderId,
    string Status,
    decimal Amount,
    DateTimeOffset CreatedAt,
    bool IsReplayed = false);
