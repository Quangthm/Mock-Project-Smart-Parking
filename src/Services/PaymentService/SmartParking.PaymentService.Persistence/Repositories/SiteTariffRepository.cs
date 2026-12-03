using Microsoft.EntityFrameworkCore;
using SmartParking.PaymentService.Application.Common.Interfaces.Persistence;
using SmartParking.PaymentService.Domain.Entities;

namespace SmartParking.PaymentService.Persistence.Repositories;

public sealed class SiteTariffRepository(PaymentDbContext db) : ISiteTariffRepository
{
    public async Task<IPaymentDbTransaction?> BeginTransactionAsync(
        Guid siteId,
        string vehicleType,
        CancellationToken ct = default)
    {
        if (!db.Database.IsRelational())
        {
            return null;
        }

        var tx = await db.Database.BeginTransactionAsync(ct);
        var lockKey = $"site-tariff:{siteId:N}:{vehicleType.Trim().ToUpperInvariant()}";
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({lockKey}, 0))",
            ct);
        return new PaymentDbTransactionWrapper(tx);
    }

    public async Task<IReadOnlyList<Tariff>> GetActiveTariffsBySiteAsync(
        Guid siteId,
        string? vehicleType,
        CancellationToken ct = default)
    {
        var query = db.Tariffs
            .AsNoTracking()
            .Where(t => t.SiteId == siteId && t.IsActive && t.DeletedAt == null);

        if (!string.IsNullOrWhiteSpace(vehicleType))
        {
            var normalized = vehicleType.Trim().ToUpperInvariant();
            query = query.Where(t => t.VehicleType == normalized);
        }

        return await query
            .OrderBy(t => t.VehicleType)
            .ThenByDescending(t => t.CreatedAt)
            .ToArrayAsync(ct);
    }

    public Task<Tariff?> GetActiveTariffForUpdateAsync(
        Guid siteId,
        string vehicleType,
        CancellationToken ct = default)
    {
        var normalized = vehicleType.Trim().ToUpperInvariant();
        return db.Tariffs
            .Where(t => t.SiteId == siteId &&
                        t.VehicleType == normalized &&
                        t.IsActive &&
                        t.DeletedAt == null)
            .OrderByDescending(t => t.CreatedAt)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<IReadOnlyList<PolicyRevision>> GetRevisionsByPolicyIdsAsync(
        IReadOnlyCollection<Guid> policyIds,
        CancellationToken ct = default)
    {
        if (policyIds.Count == 0)
        {
            return [];
        }

        return await db.PolicyRevisions
            .AsNoTracking()
            .Where(r => policyIds.Contains(r.PolicyId) && r.PolicyType == "TARIFF")
            .OrderByDescending(r => r.RevisionNumber)
            .ToArrayAsync(ct);
    }

    public async Task<IReadOnlyList<PolicyRevision>> GetRevisionsForUpdateAsync(
        Guid policyId,
        CancellationToken ct = default) =>
        await db.PolicyRevisions
            .Where(r => r.PolicyId == policyId && r.PolicyType == "TARIFF")
            .OrderByDescending(r => r.RevisionNumber)
            .ToArrayAsync(ct);

    public async Task AddTariffAsync(Tariff tariff, CancellationToken ct = default) =>
        await db.Tariffs.AddAsync(tariff, ct);

    public async Task AddRevisionAsync(PolicyRevision revision, CancellationToken ct = default) =>
        await db.PolicyRevisions.AddAsync(revision, ct);

    public Task SaveChangesAsync(CancellationToken ct = default) =>
        db.SaveChangesAsync(ct);
}
