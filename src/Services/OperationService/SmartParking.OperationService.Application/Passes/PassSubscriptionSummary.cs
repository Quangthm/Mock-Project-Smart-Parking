namespace SmartParking.OperationService.Application.Passes;

public sealed record PassSubscriptionSummary(
    Guid RequestId,
    string State,
    Guid SiteId,
    Guid VehicleId,
    string LicensePlate,
    string VehicleType,
    Guid? PlanId,
    string? ProductType,
    decimal? Amount,
    string? Currency,
    DateTimeOffset? ActiveAt,
    DateTimeOffset? ExpireAt,
    DateTimeOffset? PaymentExpiresAt,
    Guid? PaymentOrderId = null);
