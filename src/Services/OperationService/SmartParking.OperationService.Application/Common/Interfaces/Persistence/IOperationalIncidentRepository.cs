using SmartParking.OperationService.Domain.Incidents;

namespace SmartParking.OperationService.Application.Common.Interfaces.Persistence;

public interface IOperationalIncidentRepository
{
    Task<OperationalIncident?> FindByIdAsync(Guid tenantId, Guid siteId, Guid incidentId, CancellationToken ct);
    Task<OperationalIncident?> FindByIdempotencyKeyAsync(Guid siteId, string idempotencyKey, CancellationToken ct);
    Task<IReadOnlyList<OperationalIncident>> ListBySiteAsync(
        Guid tenantId,
        Guid siteId,
        string? status,
        string? incidentType,
        bool? hasEvidence,
        CancellationToken ct);
    Task<IReadOnlyList<OperationalIncidentHistoryEntry>> ListHistoryAsync(Guid incidentId, CancellationToken ct);
    Task AddAsync(OperationalIncident incident, OperationalIncidentHistoryEntry initialHistory, CancellationToken ct);
    Task AddHistoryAsync(OperationalIncidentHistoryEntry entry, CancellationToken ct);
}
