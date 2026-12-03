using Microsoft.EntityFrameworkCore;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Domain.Incidents;

namespace SmartParking.OperationService.Persistence.Repositories;

public sealed class SlotOverrideAuditRepository(ReservationDbContext db) : ISlotOverrideAuditRepository
{
    public Task<SlotOverrideAudit?> FindByIdempotencyKeyAsync(Guid siteId, string idempotencyKey, CancellationToken ct) =>
        db.SlotOverrideAudits.SingleOrDefaultAsync(
            a => a.SiteId == siteId && a.IdempotencyKey == idempotencyKey, ct);

    public async Task<IReadOnlyList<SlotOverrideAudit>> ListBySiteAsync(Guid tenantId, Guid siteId, CancellationToken ct) =>
        await db.SlotOverrideAudits.AsNoTracking()
            .Where(a => a.TenantId == tenantId && a.SiteId == siteId)
            .OrderByDescending(a => a.CreatedAt)
            .Take(200)
            .ToListAsync(ct);

    public async Task AddAsync(SlotOverrideAudit audit, CancellationToken ct) =>
        await db.SlotOverrideAudits.AddAsync(audit, ct);
}
