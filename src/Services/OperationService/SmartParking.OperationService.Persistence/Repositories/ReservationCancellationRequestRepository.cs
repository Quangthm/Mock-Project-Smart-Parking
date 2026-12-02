using Microsoft.EntityFrameworkCore;
using SmartParking.OperationService.Application.Reservations;
using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.OperationService.Persistence.Repositories;

public sealed class ReservationCancellationRequestRepository(ReservationDbContext db)
    : IReservationCancellationRequestRepository
{
    public async Task LockAdmissionAsync(Guid accountId, Guid reservationId, Guid idempotencyKey, CancellationToken ct)
    {
        RequireTransaction();
        var resource = $"reservation-cancel:{accountId:D}:{reservationId:D}:{idempotencyKey:D}";
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({resource}, 0))", ct);
    }

    public Task<ReservationCancellationRequest?> FindByKeyAsync(
        Guid accountId, Guid reservationId, Guid idempotencyKey, CancellationToken ct) =>
        db.ReservationCancellationRequests.AsNoTracking()
            .SingleOrDefaultAsync(x => x.AccountId == accountId &&
                x.ReservationId == reservationId &&
                x.IdempotencyKey == idempotencyKey, ct);

    public Task<ReservationCancellationRequest?> FindOwnAsync(Guid accountId, Guid requestId, CancellationToken ct) =>
        db.ReservationCancellationRequests.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == requestId && x.AccountId == accountId, ct);

    public Task<ReservationCancellationRequest?> FindForWorkerAsync(Guid requestId, CancellationToken ct) =>
        db.ReservationCancellationRequests.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == requestId, ct);

    public async Task<ReservationCancellationRequest?> LockAsync(Guid requestId, CancellationToken ct)
    {
        RequireTransaction();
        var row = await db.ReservationCancellationRequests.FromSqlInterpolated(
            $"SELECT * FROM reservation_cancellation_requests WHERE id = {requestId} FOR UPDATE")
            .SingleOrDefaultAsync(ct);
        if (row is not null) await db.Entry(row).ReloadAsync(ct);
        return row;
    }

    public Task<ReservationCancellationEvidence?> FindEvidenceByReservationAsync(Guid reservationId, CancellationToken ct) =>
        db.Set<ReservationCancellationEvidence>().AsNoTracking()
            .SingleOrDefaultAsync(e => e.ReservationId == reservationId, ct);

    public void Add(ReservationCancellationRequest request) =>
        db.ReservationCancellationRequests.Add(request);

    public void AddEvidence(ReservationCancellationEvidence evidence) =>
        db.Set<ReservationCancellationEvidence>().Add(evidence);

    private void RequireTransaction()
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Cancellation guards require a UoW transaction.");
    }
}
