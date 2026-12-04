namespace SmartParking.OperationService.Application.Passes;

public sealed record SubscribedVehicleRecord(
    Guid SubscriptionId,
    Guid TenantId,
    Guid SiteId,
    string LicensePlate,
    string VehicleType,
    Guid TransactionId,
    DateTimeOffset ActiveAt,
    DateTimeOffset ExpireAt);
