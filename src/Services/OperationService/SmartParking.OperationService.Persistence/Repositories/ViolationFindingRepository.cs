using Microsoft.EntityFrameworkCore;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Domain.Incidents;

namespace SmartParking.OperationService.Persistence.Repositories;

public sealed class ViolationFindingRepository(ReservationDbContext db) : IViolationFindingRepository
{
    public Task<ViolationFinding?> FindByIdAsync(Guid tenantId, Guid siteId, Guid violationId, CancellationToken ct) =>
        db.ViolationFindings.SingleOrDefaultAsync(
            v => v.Id == violationId && v.TenantId == tenantId && v.SiteId == siteId, ct);

    public Task<ViolationFinding?> FindByIdempotencyKeyAsync(Guid siteId, string idempotencyKey, CancellationToken ct) =>
        db.ViolationFindings.SingleOrDefaultAsync(
            v => v.SiteId == siteId && v.IdempotencyKey == idempotencyKey, ct);

    public async Task<IReadOnlyList<ViolationFinding>> ListBySiteAsync(
        Guid tenantId, Guid siteId, string? status, CancellationToken ct)
    {
        var query = db.ViolationFindings.AsNoTracking()
            .Where(v => v.TenantId == tenantId && v.SiteId == siteId);

        if (!string.IsNullOrWhiteSpace(status))
        {
            var normalized = status.Trim().ToUpperInvariant();
            query = query.Where(v => v.Status == normalized);
        }

        return await query
            .OrderByDescending(v => v.ReceiptTime)
            .ThenByDescending(v => v.CreatedAt)
            .Take(200)
            .ToListAsync(ct);
    }

    public async Task AddAsync(ViolationFinding finding, CancellationToken ct) =>
        await db.ViolationFindings.AddAsync(finding, ct);
}
