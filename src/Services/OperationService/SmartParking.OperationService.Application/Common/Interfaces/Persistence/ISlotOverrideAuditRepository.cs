using SmartParking.OperationService.Domain.Incidents;

namespace SmartParking.OperationService.Application.Common.Interfaces.Persistence;

public interface ISlotOverrideAuditRepository
{
    Task<SlotOverrideAudit?> FindByIdempotencyKeyAsync(Guid siteId, string idempotencyKey, CancellationToken ct);
    Task<IReadOnlyList<SlotOverrideAudit>> ListBySiteAsync(Guid tenantId, Guid siteId, CancellationToken ct);
    Task AddAsync(SlotOverrideAudit audit, CancellationToken ct);
}
