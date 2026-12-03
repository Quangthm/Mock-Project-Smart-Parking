using SmartParking.OperationService.Domain.Entities;

namespace SmartParking.OperationService.Application.Common.Interfaces.Persistence;

public interface IFinancialAppealRepository
{
    Task<FinancialAppeal?> GetByIdAsync(Guid appealId, CancellationToken ct = default);
    Task<FinancialAppeal?> GetCurrentAsync(Guid appealId, CancellationToken ct = default);
    Task<FinancialAppeal?> GetByIdForDriverAsync(Guid appealId, Guid driverAccountId, CancellationToken ct = default);
    Task<FinancialAppeal?> FindByIdempotencyKeyAsync(Guid driverAccountId, string idempotencyKey, CancellationToken ct = default);
    Task<bool> HasExistingForTargetAsync(Guid driverAccountId, string targetType, Guid targetId, CancellationToken ct = default);
    Task<IReadOnlyList<FinancialAppeal>> ListByDriverAsync(Guid driverAccountId, CancellationToken ct = default);
    Task<IReadOnlyList<FinancialAppeal>> ListBySiteAsync(Guid tenantId, Guid siteId, string? status, CancellationToken ct = default);
    Task<IReadOnlyList<FinancialAppeal>> ListAcceptedPostCutoffByOrderAsync(Guid paymentOrderId, CancellationToken ct = default);
    Task<IReadOnlyList<FinancialAppeal>> ListAcceptedPostCutoffBySessionAsync(Guid sessionId, CancellationToken ct = default);
    Task<IReadOnlyList<FinancialAppealHistory>> ListHistoryAsync(Guid appealId, CancellationToken ct = default);
    Task AddAsync(FinancialAppeal appeal, CancellationToken ct = default);
    Task AddHistoryAsync(FinancialAppealHistory entry, CancellationToken ct = default);
}
