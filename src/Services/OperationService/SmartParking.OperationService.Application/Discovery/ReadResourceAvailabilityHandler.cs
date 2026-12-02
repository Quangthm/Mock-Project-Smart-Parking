using MediatR;

namespace SmartParking.OperationService.Application.Discovery;

public sealed class ReadResourceAvailabilityHandler(IDiscoveryCapacityBatchReader reader, TimeProvider clock)
    : IRequestHandler<ReadResourceAvailability, DiscoveryCapacityResult>
{
    public async Task<DiscoveryCapacityResult> Handle(ReadResourceAvailability query, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var scope = query.Scope;
        var now = clock.GetUtcNow();
        var age = now - scope.FacilityObservedAt;
        if (age < -query.PositiveSkew || query.SelectedPoint - now > ReadResourceAvailability.MaximumLookahead + query.PositiveSkew)
            throw DiscoveryFailure.Invalid();
        if (age > query.InputMaxAge) throw new DiscoveryFailure(504, "DEPENDENCY_TIMEOUT");

        var results = await reader.ReadAsync([scope], ReadResourceAvailability.Category, query.TargetAt, query.Stay, ct);
        if (results.Count != 1) throw DiscoveryFailure.Unavailable();
        var result = results[0];
        if (result.TenantId != scope.TenantId || result.SiteId != scope.SiteId ||
            result.ConfigurationVersion != scope.ConfigurationVersion || result.FacilityObservedAt != scope.FacilityObservedAt ||
            result.EvaluatedAt == default || result.VisibleInventoryComplete != scope.VisibleInventory!.Complete)
            throw DiscoveryFailure.Unavailable();
        if (query.SelectedPoint - result.EvaluatedAt > ReadResourceAvailability.MaximumLookahead)
            throw DiscoveryFailure.Invalid();
        if (result.Calculation is { } calculation)
        {
            var target = calculation.Target;
            if (query.SelectedPoint < result.EvaluatedAt || target.EvaluatedAt != result.EvaluatedAt || target.Purpose != query.Purpose ||
                target.VehicleType != ReadResourceAvailability.Category || target.RequestedStay != query.Stay ||
                target.TargetAt != (query.SelectedPoint ?? result.EvaluatedAt))
                throw DiscoveryFailure.Unavailable();
        }
        return result;
    }
}
