using Microsoft.EntityFrameworkCore;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Domain.Entities;

namespace SmartParking.OperationService.Persistence.Repositories;

public sealed class SessionFineRepository(ReservationDbContext db) : ISessionFineRepository
{
    public Task<SessionFine?> GetByIdAsync(Guid fineId, CancellationToken ct = default) =>
        db.SessionFines.FirstOrDefaultAsync(x => x.Id == fineId, ct);

    public async Task<SessionFine?> GetCurrentAsync(Guid fineId, CancellationToken ct = default)
    {
        var fine = await GetByIdAsync(fineId, ct);
        if (fine is null) return null;
        var entry = db.Entry(fine);
        await entry.ReloadAsync(ct);
        return entry.State == EntityState.Detached ? null : fine;
    }

    public async Task<IReadOnlyList<SessionFine>> ListBySessionAsync(Guid sessionId, CancellationToken ct = default) =>
        await db.SessionFines
            .Where(x => x.SessionId == sessionId)
            .OrderBy(x => x.IssuedAt)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<SessionFine>> ListOpenBySessionAsync(Guid sessionId, CancellationToken ct = default)
    {
        // A scoped context can already track the fine observed before a competing appeal committed.
        var tracked = db.SessionFines.Local.Where(f => f.SessionId == sessionId).Select(f => f.Id).ToHashSet();
        var open = await db.SessionFines
            .Where(x => x.SessionId == sessionId
                && (x.Status == SessionFine.StatusIssued || x.Status == SessionFine.StatusAdjusted)
                && x.AdjustedAmount > 0)
            .OrderBy(x => x.IssuedAt)
            .ToListAsync(ct);
        foreach (var fine in open.Where(f => tracked.Contains(f.Id)))
            await db.Entry(fine).ReloadAsync(ct);
        return open;
    }

    public async Task<IReadOnlyList<SessionFine>> ListByAccountAsync(Guid accountId, CancellationToken ct = default) =>
        await db.SessionFines
            .AsNoTracking()
            .Where(x => x.AccountId == accountId)
            .OrderByDescending(x => x.IssuedAt)
            .ToListAsync(ct);

    public async Task AddAsync(SessionFine fine, CancellationToken ct = default) =>
        await db.SessionFines.AddAsync(fine, ct);
}
