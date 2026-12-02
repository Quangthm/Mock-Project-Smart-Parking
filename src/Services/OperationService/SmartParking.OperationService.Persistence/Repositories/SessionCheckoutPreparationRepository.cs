using Microsoft.EntityFrameworkCore;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Domain.Entities;

namespace SmartParking.OperationService.Persistence.Repositories;

public sealed class SessionCheckoutPreparationRepository(ReservationDbContext db) : ISessionCheckoutPreparationRepository
{
    public Task<SessionCheckoutPreparation?> GetLatestBySessionAsync(Guid sessionId, CancellationToken ct = default) =>
        db.SessionCheckoutPreparations
            .Where(x => x.SessionId == sessionId)
            .OrderByDescending(x => x.CutoffAt)
            .FirstOrDefaultAsync(ct);

    public Task<SessionCheckoutPreparation?> GetByOrderIdAsync(Guid orderId, CancellationToken ct = default) =>
        db.SessionCheckoutPreparations
            .FirstOrDefaultAsync(x => x.PaymentOrderId == orderId, ct);

    public Task<SessionCheckoutPreparation?> GetByIdAsync(Guid preparationId, CancellationToken ct = default) =>
        db.SessionCheckoutPreparations.FirstOrDefaultAsync(x => x.Id == preparationId, ct);

    public async Task AddAsync(SessionCheckoutPreparation preparation, CancellationToken ct = default) =>
        await db.SessionCheckoutPreparations.AddAsync(preparation, ct);
}
