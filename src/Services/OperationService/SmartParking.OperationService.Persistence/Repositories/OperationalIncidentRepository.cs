using Microsoft.EntityFrameworkCore;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Domain.Incidents;

namespace SmartParking.OperationService.Persistence.Repositories;

public sealed class OperationalIncidentRepository(ReservationDbContext db) : IOperationalIncidentRepository
{
    public Task<OperationalIncident?> FindByIdAsync(Guid tenantId, Guid siteId, Guid incidentId, CancellationToken ct) =>
        db.OperationalIncidents.SingleOrDefaultAsync(
            i => i.Id == incidentId && i.TenantId == tenantId && i.SiteId == siteId, ct);

    public Task<OperationalIncident?> FindByIdempotencyKeyAsync(Guid siteId, string idempotencyKey, CancellationToken ct) =>
        db.OperationalIncidents.SingleOrDefaultAsync(
            i => i.SiteId == siteId && i.IdempotencyKey == idempotencyKey, ct);

    public async Task<IReadOnlyList<OperationalIncident>> ListBySiteAsync(
        Guid tenantId,
        Guid siteId,
        string? status,
        string? incidentType,
        bool? hasEvidence,
        CancellationToken ct)
    {
        var query = db.OperationalIncidents.AsNoTracking()
            .Where(i => i.TenantId == tenantId && i.SiteId == siteId);

        if (!string.IsNullOrWhiteSpace(status))
        {
            var normalizedStatus = status.Trim().ToUpperInvariant();
            query = query.Where(i => i.Status == normalizedStatus);
        }

        if (!string.IsNullOrWhiteSpace(incidentType))
        {
            var normalizedType = incidentType.Trim().ToUpperInvariant();
            query = query.Where(i => i.IncidentType == normalizedType);
        }

        if (hasEvidence.HasValue)
        {
            query = query.Where(i => i.EvidenceAvailable == hasEvidence.Value);
        }

        return await query
            .OrderByDescending(i => i.ReceiptTime)
            .ThenByDescending(i => i.CreatedAt)
            .Take(200)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<OperationalIncidentHistoryEntry>> ListHistoryAsync(Guid incidentId, CancellationToken ct) =>
        await db.OperationalIncidentHistory.AsNoTracking()
            .Where(h => h.IncidentId == incidentId)
            .OrderBy(h => h.OccurredAt)
            .ToListAsync(ct);

    public async Task AddAsync(OperationalIncident incident, OperationalIncidentHistoryEntry initialHistory, CancellationToken ct)
    {
        await db.OperationalIncidents.AddAsync(incident, ct);
        await db.OperationalIncidentHistory.AddAsync(initialHistory, ct);
    }

    public async Task AddHistoryAsync(OperationalIncidentHistoryEntry entry, CancellationToken ct) =>
        await db.OperationalIncidentHistory.AddAsync(entry, ct);
}
