namespace SmartParking.OperationService.Persistence.Entities;

public sealed class SubscribedVehicleRow
{
    public Guid SubscriptionId { get; set; }
    public Guid TenantId { get; set; }
    public Guid SiteId { get; set; }
    public string LicensePlate { get; set; } = string.Empty;
    public string VehicleType { get; set; } = string.Empty;
    public Guid TransactionId { get; set; }
    public DateTimeOffset ActiveAt { get; set; }
    public DateTimeOffset ExpireAt { get; set; }
}
