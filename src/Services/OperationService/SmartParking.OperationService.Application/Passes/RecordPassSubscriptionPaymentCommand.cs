using MediatR;

namespace SmartParking.OperationService.Application.Passes;

public sealed record RecordPassSubscriptionPaymentCommand(
    Guid EventId,
    Guid PaymentOrderId,
    Guid PaymentTransactionId,
    Guid TenantId,
    Guid SiteId,
    Guid? AccountId,
    Guid ReferenceId,
    string ReferenceType,
    string? PlateNumber,
    decimal Amount,
    string Currency,
    DateTimeOffset PaidAt) : IRequest;
