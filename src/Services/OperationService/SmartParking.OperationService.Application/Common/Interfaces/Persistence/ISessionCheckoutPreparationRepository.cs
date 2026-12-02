using SmartParking.OperationService.Domain.Entities;

namespace SmartParking.OperationService.Application.Common.Interfaces.Persistence;

public interface ISessionCheckoutPreparationRepository
{
    Task<SessionCheckoutPreparation?> GetLatestBySessionAsync(Guid sessionId, CancellationToken ct = default);
    Task<SessionCheckoutPreparation?> GetByOrderIdAsync(Guid orderId, CancellationToken ct = default);
    Task<SessionCheckoutPreparation?> GetByIdAsync(Guid preparationId, CancellationToken ct = default);
    Task AddAsync(SessionCheckoutPreparation preparation, CancellationToken ct = default);
}
