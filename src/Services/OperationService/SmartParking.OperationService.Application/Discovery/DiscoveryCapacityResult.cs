using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.OperationService.Application.Discovery;

public sealed record DiscoveryCapacityResult(Guid TenantId, Guid SiteId, Guid ConfigurationVersion,
    DateTimeOffset FacilityObservedAt, DateTimeOffset EvaluatedAt, AvailabilityCalculation? Calculation)
{
    public DiscoveryCapacityResult(DiscoveryCapacityScope scope, DateTimeOffset evaluatedAt, AvailabilityCalculation? calculation)
        : this(scope.TenantId, scope.SiteId, scope.ConfigurationVersion, scope.FacilityObservedAt, evaluatedAt, calculation)
    {
        VisibleInventoryComplete = scope.VisibleInventory?.Complete;
    }

    // Null for ordinary-only reads. Completeness attests visible membership, never physical freshness.
    public bool? VisibleInventoryComplete { get; }
}
