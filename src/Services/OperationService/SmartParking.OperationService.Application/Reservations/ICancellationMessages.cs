namespace SmartParking.OperationService.Application.Reservations;

public interface ICancellationMessages
{
    Task RequestFinalizationAsync(Guid cancellationRequestId, CancellationToken ct);
    Task WakeAsync(Guid cancellationRequestId, DateTimeOffset deadline, CancellationToken ct);
}
