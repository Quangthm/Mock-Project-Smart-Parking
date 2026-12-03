using SmartParking.OperationService.Domain.Incidents;

namespace SmartParking.OperationService.Application.Common.Interfaces.Persistence;

public interface IConflictRecoveryRepository
{
    Task<ConflictRecoveryRecord?> FindByIdempotencyKeyAsync(Guid siteId, string idempotencyKey, CancellationToken ct);
    Task<IReadOnlyList<ConflictRecoveryRecord>> ListByReservationAsync(Guid tenantId, Guid siteId, Guid reservationId, CancellationToken ct);
    Task AddAsync(ConflictRecoveryRecord record, CancellationToken ct);
}
