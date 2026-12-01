using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.OperationService.Application.Discovery;

public interface IDiscoveryCapacityBatchReader
{
    Task<IReadOnlyList<DiscoveryCapacityResult>> ReadAsync(IReadOnlyList<DiscoveryCapacityScope> sites,
        string category, DateTimeOffset? targetAt, ReservationInterval? requestedStay, CancellationToken ct);
}
