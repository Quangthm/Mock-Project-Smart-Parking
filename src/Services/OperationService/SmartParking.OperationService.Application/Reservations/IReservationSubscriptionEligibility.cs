using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.OperationService.Application.Reservations;

public interface IReservationSubscriptionEligibility
{
    Task LockAsync(string canonicalPlate, Guid tenantId, Guid siteId, CancellationToken ct);
    Task<PlateCoverage> EvaluateAsync(string canonicalPlate, Guid tenantId, Guid siteId, ReservationInterval interval,
        DateTimeOffset now, CancellationToken ct);
}
