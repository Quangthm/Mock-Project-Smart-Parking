using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.OperationService.Application.Discovery;

// InventoryComplete attests ordinary membership. PhysicallyOccupied independently lists all occupied
// ordinary IDs at the Facility observation; null means the physical evidence is missing or partial.
public sealed record DiscoveryCapacityScope(Guid TenantId, Guid SiteId, Guid ConfigurationVersion,
    DateTimeOffset FacilityObservedAt, IReadOnlyCollection<NamedCapacityResource> Resources,
    IReadOnlySet<Guid>? PhysicallyOccupied, bool InventoryComplete,
    IReadOnlySet<Guid>? ExcludedWithPossibleOccupants = null, DiscoveryVisibleInventory? VisibleInventory = null);
