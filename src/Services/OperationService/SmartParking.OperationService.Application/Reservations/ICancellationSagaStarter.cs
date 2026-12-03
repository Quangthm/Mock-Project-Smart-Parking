namespace SmartParking.OperationService.Application.Reservations;

public interface ICancellationSagaStarter
{
    Task StartAsync(Guid cancellationRequestId, DateTimeOffset deadline, CancellationToken ct);
}
