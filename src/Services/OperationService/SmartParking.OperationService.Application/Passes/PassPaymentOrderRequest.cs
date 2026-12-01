namespace SmartParking.OperationService.Application.Passes;

public sealed record PassPaymentOrderRequest(
    Guid SubscriptionId,
    Guid TenantId,
    Guid SiteId,
    Guid AccountId,
    string LicensePlate,
    decimal Amount,
    string Currency,
    int PaymentHoldMinutes,
    bool DemoPurchase,
    string IdempotencyKey);
