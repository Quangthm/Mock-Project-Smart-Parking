using Microsoft.EntityFrameworkCore;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Domain.Incidents;

namespace SmartParking.OperationService.Persistence.Repositories;

public sealed class ConflictRecoveryRepository(ReservationDbContext db) : IConflictRecoveryRepository
{
    public Task<ConflictRecoveryRecord?> FindByIdempotencyKeyAsync(Guid siteId, string idempotencyKey, CancellationToken ct) =>
        db.ConflictRecoveryRecords.SingleOrDefaultAsync(
            r => r.SiteId == siteId && r.IdempotencyKey == idempotencyKey, ct);

    public async Task<IReadOnlyList<ConflictRecoveryRecord>> ListByReservationAsync(
        Guid tenantId, Guid siteId, Guid reservationId, CancellationToken ct) =>
        await db.ConflictRecoveryRecords.AsNoTracking()
            .Where(r => r.TenantId == tenantId && r.SiteId == siteId && r.ReservationId == reservationId)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(ct);

    public async Task AddAsync(ConflictRecoveryRecord record, CancellationToken ct) =>
        await db.ConflictRecoveryRecords.AddAsync(record, ct);
}
