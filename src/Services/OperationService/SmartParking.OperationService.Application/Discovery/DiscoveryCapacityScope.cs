using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.OperationService.Application.Discovery;

public sealed record DiscoveryCapacityScope(Guid TenantId, Guid SiteId, Guid ConfigurationVersion,
    DateTimeOffset FacilityObservedAt, IReadOnlyCollection<NamedCapacityResource> Resources,
    IReadOnlySet<Guid> PhysicallyOccupied, bool InventoryComplete,
    IReadOnlySet<Guid>? ExcludedWithPossibleOccupants = null);
