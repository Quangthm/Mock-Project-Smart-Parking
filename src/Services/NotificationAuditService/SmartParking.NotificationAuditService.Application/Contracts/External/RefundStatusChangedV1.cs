namespace SmartParking.PaymentService.Domain.Events;

public sealed record RefundStatusChangedV1(
    Guid RefundRequestId,
    Guid TenantId,
    Guid PaymentOrderId,
    string? SourceReferenceType,
    Guid? SourceReferenceId,
    string Status,
    decimal Amount,
    Guid? DriverAccountId,
    DateTimeOffset OccurredAt);
