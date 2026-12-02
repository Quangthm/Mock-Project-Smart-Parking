using System.Text.Json.Serialization;

namespace SmartParking.PaymentService.Application.DTOs.PassPlans;

public sealed record CreateMonthlyPassOrderRequest(
    [property: JsonPropertyName("tenantId")] Guid TenantId,
    [property: JsonPropertyName("siteId")] Guid SiteId,
    [property: JsonPropertyName("subscriptionId")] Guid SubscriptionId,
    [property: JsonPropertyName("accountId")] Guid AccountId,
    [property: JsonPropertyName("licensePlate")] string LicensePlate,
    [property: JsonPropertyName("amount")] decimal Amount,
    [property: JsonPropertyName("currency")] string Currency,
    [property: JsonPropertyName("paymentHoldMinutes")] int PaymentHoldMinutes,
    [property: JsonPropertyName("demoPurchase")] bool DemoPurchase,
    [property: JsonPropertyName("idempotencyKey")] string IdempotencyKey);
