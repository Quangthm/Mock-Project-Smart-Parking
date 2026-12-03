using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.OperationService.Application.Reservations;

public interface IReservationCancellationRequestRepository
{
    Task LockAdmissionAsync(Guid accountId, Guid reservationId, Guid idempotencyKey, CancellationToken ct);
    Task<ReservationCancellationRequest?> FindByKeyAsync(Guid accountId, Guid reservationId, Guid idempotencyKey, CancellationToken ct);
    Task<ReservationCancellationRequest?> FindOwnAsync(Guid accountId, Guid requestId, CancellationToken ct);
    Task<ReservationCancellationRequest?> FindForWorkerAsync(Guid requestId, CancellationToken ct);
    Task<ReservationCancellationRequest?> LockAsync(Guid requestId, CancellationToken ct);
    Task<ReservationCancellationEvidence?> FindEvidenceByReservationAsync(Guid reservationId, CancellationToken ct);
    void Add(ReservationCancellationRequest request);
    void AddEvidence(ReservationCancellationEvidence evidence);
}
