using MassTransit;

namespace SmartParking.OperationService.Infrastructure.Messaging;

[MessageUrn("SmartParking.PaymentService.Domain.Events:RefundStatusChangedV1")]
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
