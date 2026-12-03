using Microsoft.EntityFrameworkCore;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Domain.Entities;

namespace SmartParking.OperationService.Persistence.Repositories;

public sealed class SessionFineRepository(ReservationDbContext db) : ISessionFineRepository
{
    public Task<SessionFine?> GetByIdAsync(Guid fineId, CancellationToken ct = default) =>
        db.SessionFines.FirstOrDefaultAsync(x => x.Id == fineId, ct);

    public async Task<IReadOnlyList<SessionFine>> ListBySessionAsync(Guid sessionId, CancellationToken ct = default) =>
        await db.SessionFines
            .Where(x => x.SessionId == sessionId)
            .OrderBy(x => x.IssuedAt)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<SessionFine>> ListOpenBySessionAsync(Guid sessionId, CancellationToken ct = default) =>
        await db.SessionFines
            .Where(x => x.SessionId == sessionId
                && (x.Status == SessionFine.StatusIssued || x.Status == SessionFine.StatusAdjusted)
                && x.AdjustedAmount > 0)
            .OrderBy(x => x.IssuedAt)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<SessionFine>> ListByAccountAsync(Guid accountId, CancellationToken ct = default) =>
        await db.SessionFines
            .AsNoTracking()
            .Where(x => x.AccountId == accountId)
            .OrderByDescending(x => x.IssuedAt)
            .ToListAsync(ct);

    public async Task AddAsync(SessionFine fine, CancellationToken ct = default) =>
        await db.SessionFines.AddAsync(fine, ct);
}
