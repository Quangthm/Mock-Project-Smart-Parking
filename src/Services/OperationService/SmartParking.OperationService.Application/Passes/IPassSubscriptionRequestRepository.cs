using SmartParking.OperationService.Domain.PassPlans;
using SmartParking.OperationService.Domain.Entities;

namespace SmartParking.OperationService.Application.Passes;

public interface IPassSubscriptionRequestRepository
{
    Task LockIdempotencyAsync(Guid accountId, Guid key, CancellationToken ct);
    Task LockVehicleAsync(Guid tenantId, Guid siteId, string licensePlate, CancellationToken ct);
    Task<bool> HasCurrentOrPendingCoverageAsync(Guid tenantId, Guid siteId, string licensePlate, DateTimeOffset now, CancellationToken ct);
    Task<PassSubscriptionRequest?> FindByKeyAsync(Guid accountId, Guid key, CancellationToken ct);
    Task<PassSubscriptionRequest?> FindOwnAsync(Guid accountId, Guid id, CancellationToken ct);
    Task<IReadOnlyList<(PassSubscriptionRequest? Request, SubscribedVehicleRow? Entitlement)>> ReadReservationCoverageAsync(
        Guid tenantId, Guid siteId, string canonicalPlate, DateTimeOffset now, DateTimeOffset start, DateTimeOffset end,
        CancellationToken ct);
    Task<IReadOnlyList<PassSubscriptionRequest>> ListOwnAsync(Guid accountId, DateTimeOffset now, CancellationToken ct);
    Task<IReadOnlyList<SubscribedVehicleRow>> ListActiveSubscribedVehiclesAsync(
        IReadOnlyCollection<string> canonicalPlates, DateTimeOffset now, CancellationToken ct);
    Task<PassSubscriptionRequest?> LockAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<Guid>> DueAsync(DateTimeOffset now, CancellationToken ct);
    void Add(PassSubscriptionRequest request);
    void AddSubscribedVehicle(SubscribedVehicleRecord record);
}
