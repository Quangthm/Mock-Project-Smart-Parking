using Microsoft.EntityFrameworkCore;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Domain.Entities;

namespace SmartParking.OperationService.Persistence.Repositories;

public sealed class FinancialAppealRepository(ReservationDbContext db) : IFinancialAppealRepository
{
    public Task<FinancialAppeal?> GetByIdAsync(Guid appealId, CancellationToken ct = default) =>
        db.FinancialAppeals.FirstOrDefaultAsync(x => x.Id == appealId, ct);

    public async Task<FinancialAppeal?> GetCurrentAsync(Guid appealId, CancellationToken ct = default)
    {
        var appeal = await GetByIdAsync(appealId, ct);
        if (appeal is null) return null;
        var entry = db.Entry(appeal);
        await entry.ReloadAsync(ct);
        return entry.State == EntityState.Detached ? null : appeal;
    }

    public Task<FinancialAppeal?> GetByIdForDriverAsync(Guid appealId, Guid driverAccountId, CancellationToken ct = default) =>
        db.FinancialAppeals.FirstOrDefaultAsync(x => x.Id == appealId && x.DriverAccountId == driverAccountId, ct);

    public Task<FinancialAppeal?> FindByIdempotencyKeyAsync(Guid driverAccountId, string idempotencyKey, CancellationToken ct = default) =>
        db.FinancialAppeals.FirstOrDefaultAsync(
            x => x.DriverAccountId == driverAccountId && x.IdempotencyKey == idempotencyKey,
            ct);

    public Task<bool> HasExistingForTargetAsync(Guid driverAccountId, string targetType, Guid targetId, CancellationToken ct = default) =>
        db.FinancialAppeals.AnyAsync(
            x => x.DriverAccountId == driverAccountId && x.TargetType == targetType && x.TargetId == targetId,
            ct);

    public async Task<IReadOnlyList<FinancialAppeal>> ListByDriverAsync(Guid driverAccountId, CancellationToken ct = default) =>
        await db.FinancialAppeals
            .AsNoTracking()
            .Where(x => x.DriverAccountId == driverAccountId)
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<FinancialAppeal>> ListBySiteAsync(Guid tenantId, Guid siteId, string? status, CancellationToken ct = default)
    {
        var query = db.FinancialAppeals
            .AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.SiteId == siteId);
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(x => x.Status == status.Trim().ToUpperInvariant());
        return await query.OrderByDescending(x => x.CreatedAt).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<FinancialAppeal>> ListAcceptedPostCutoffByOrderAsync(Guid paymentOrderId, CancellationToken ct = default) =>
        await db.FinancialAppeals
            .Where(x => x.PaymentOrderId == paymentOrderId
                && x.Status == FinancialAppeal.StatusAccepted
                && x.ResolutionMode == FinancialAppeal.ResolutionPostCutoffAdjustment
                && x.OutstandingAdjustmentAmount > 0)
            .OrderBy(x => x.DecidedAt)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<FinancialAppeal>> ListAcceptedPostCutoffBySessionAsync(Guid sessionId, CancellationToken ct = default) =>
        await db.FinancialAppeals
            .Where(x => x.SessionId == sessionId
                && x.Status == FinancialAppeal.StatusAccepted
                && x.ResolutionMode == FinancialAppeal.ResolutionPostCutoffAdjustment
                && x.OutstandingAdjustmentAmount > 0)
            .OrderBy(x => x.DecidedAt)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<FinancialAppealHistory>> ListHistoryAsync(Guid appealId, CancellationToken ct = default) =>
        await db.FinancialAppealHistory
            .AsNoTracking()
            .Where(x => x.AppealId == appealId)
            .OrderBy(x => x.CreatedAt)
            .ToListAsync(ct);

    public async Task AddAsync(FinancialAppeal appeal, CancellationToken ct = default) =>
        await db.FinancialAppeals.AddAsync(appeal, ct);

    public async Task AddHistoryAsync(FinancialAppealHistory entry, CancellationToken ct = default) =>
        await db.FinancialAppealHistory.AddAsync(entry, ct);
}
