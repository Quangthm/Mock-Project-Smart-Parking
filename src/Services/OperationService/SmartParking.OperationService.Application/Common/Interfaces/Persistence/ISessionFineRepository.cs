using SmartParking.OperationService.Domain.Entities;

namespace SmartParking.OperationService.Application.Common.Interfaces.Persistence;

public interface ISessionFineRepository
{
    Task<SessionFine?> GetByIdAsync(Guid fineId, CancellationToken ct = default);
    Task<SessionFine?> GetCurrentAsync(Guid fineId, CancellationToken ct = default);
    Task<IReadOnlyList<SessionFine>> ListBySessionAsync(Guid sessionId, CancellationToken ct = default);
    Task<IReadOnlyList<SessionFine>> ListOpenBySessionAsync(Guid sessionId, CancellationToken ct = default);
    Task<IReadOnlyList<SessionFine>> ListByAccountAsync(Guid accountId, CancellationToken ct = default);
    Task AddAsync(SessionFine fine, CancellationToken ct = default);
}
