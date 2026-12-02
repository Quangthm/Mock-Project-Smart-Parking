namespace SmartParking.OperationService.Application.Passes;

public sealed record PassLatePayment(Guid SubscriptionId, Guid PaymentOrderId, Guid PaymentTransactionId,
    Guid TenantId, Guid SiteId, Guid AccountId);
