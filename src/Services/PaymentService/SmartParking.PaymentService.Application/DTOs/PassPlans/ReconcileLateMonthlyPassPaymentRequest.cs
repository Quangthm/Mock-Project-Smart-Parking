namespace SmartParking.PaymentService.Application.DTOs.PassPlans;

public sealed record ReconcileLateMonthlyPassPaymentRequest(
    Guid SubscriptionId,
    Guid PaymentOrderId,
    Guid PaymentTransactionId,
    Guid TenantId,
    Guid SiteId,
    Guid AccountId);
