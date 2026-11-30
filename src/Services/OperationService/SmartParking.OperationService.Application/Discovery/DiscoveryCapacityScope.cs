using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.OperationService.Application.Discovery;

// Each certificate covers ordinary stock for its own structural time window.
public sealed record DiscoveryCapacityScope(Guid TenantId, Guid SiteId, Guid ConfigurationVersion,
    DateTimeOffset FacilityObservedAt, IReadOnlyCollection<NamedCapacityResource> Resources,
    bool PointStockComplete, bool StayStockComplete, DiscoveryVisibleInventory? VisibleInventory = null)
{
    public const int MaxSitesPerBatch = 100;
    public const int MaxRegisteredIdsPerBatch = 2048;
}
