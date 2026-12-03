using MassTransit;
using SmartParking.OperationService.Application.Reservations;

namespace SmartParking.OperationService.Infrastructure.Reservations;

public sealed class CancellationMessages(ISendEndpointProvider endpoints) : ICancellationMessages, ICancellationSagaStarter
{
    internal const string SagaQueue = "operations-reservation-cancellation-v1";
    internal const string FinalizationQueue = "operations-reservation-cancellation-finalize-v1";

    public async Task StartAsync(Guid cancellationRequestId, DateTimeOffset deadline, CancellationToken ct)
    {
        await SendAsync(SagaQueue, new StartCancellationAdmission(cancellationRequestId), cancellationRequestId, ct);
        await SendAsync(
            AdmissionMessages.DeadlineQueue,
            new RegisterReservationDeadline(ReservationDeadlineKind.Cancellation, cancellationRequestId, deadline),
            cancellationRequestId,
            ct);
    }

    public Task RequestFinalizationAsync(Guid cancellationRequestId, CancellationToken ct) =>
        SendAsync(FinalizationQueue, new FinalizeCancellationCommand(cancellationRequestId), cancellationRequestId, ct);

    public Task WakeAsync(Guid cancellationRequestId, DateTimeOffset deadline, CancellationToken ct) =>
        SendAsync(SagaQueue, new CheckCancellationDeadline(cancellationRequestId, deadline), cancellationRequestId, ct);

    private async Task SendAsync<T>(string queue, T message, Guid workflow, CancellationToken ct) where T : class
    {
        var endpoint = await endpoints.GetSendEndpoint(new Uri($"queue:{queue}"));
        await endpoint.Send(message, send => send.CorrelationId = workflow, ct);
    }
}
