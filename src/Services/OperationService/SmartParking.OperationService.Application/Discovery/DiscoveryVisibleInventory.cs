using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.OperationService.Application.Discovery;

// Membership is for one authorized Facility read. A complete visible set may omit ordinary bays
// outside the caller's visibility. ConfigurationVersion alone does not certify a model asset.
public sealed record DiscoveryVisibleInventory(Guid TenantId, Guid SiteId, Guid ConfigurationVersion,
    DateTimeOffset FacilityObservedAt, string RequestedCategory, DateTimeOffset? TargetAt,
    ReservationInterval? RequestedStay, bool Complete, IReadOnlyCollection<DiscoveryVisibleResource> Resources);
