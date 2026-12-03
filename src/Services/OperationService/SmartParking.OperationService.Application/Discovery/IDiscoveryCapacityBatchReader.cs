using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.OperationService.Application.Discovery;

public interface IDiscoveryCapacityBatchReader
{
    Task<Dictionary<Guid, Guid>> ReadActiveTenantsAsync(Guid[] siteIds, CancellationToken ct);
    Task<DiscoveryCapacityResult> ReadCurrentForGuardedScanAsync(DiscoveryCapacityScope scope, string plate, CancellationToken ct);
    Task<IReadOnlyList<DiscoveryCapacityResult>> ReadAsync(IReadOnlyList<DiscoveryCapacityScope> sites,
        string category, DateTimeOffset? targetAt, ReservationInterval? requestedStay, CancellationToken ct);
}
