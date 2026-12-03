using SmartParking.OperationService.Domain.Incidents;

namespace SmartParking.OperationService.Application.Common.Interfaces.Persistence;

public interface IViolationFindingRepository
{
    Task<ViolationFinding?> FindByIdAsync(Guid tenantId, Guid siteId, Guid violationId, CancellationToken ct);
    Task<ViolationFinding?> FindByIdempotencyKeyAsync(Guid siteId, string idempotencyKey, CancellationToken ct);
    Task<IReadOnlyList<ViolationFinding>> ListBySiteAsync(Guid tenantId, Guid siteId, string? status, CancellationToken ct);
    Task AddAsync(ViolationFinding finding, CancellationToken ct);
}
