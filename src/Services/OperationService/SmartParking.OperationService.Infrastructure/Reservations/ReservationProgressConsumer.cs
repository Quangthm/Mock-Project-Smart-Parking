using MassTransit;
using SmartParking.OperationService.Application.Reservations;

namespace SmartParking.OperationService.Infrastructure.Reservations;

public sealed class ReservationProgressConsumer(
    IReservationRequestRepository requests,
    IReservationCancellationRequestRepository cancellations,
    IReservationBookingRepository bookings,
    IReservationProgressRelay relay) : IConsumer<ReservationProgressChanged>
{
    public async Task Consume(ConsumeContext<ReservationProgressChanged> context)
    {
        var change = context.Message;
        var ct = context.CancellationToken;
        var request = await requests.FindOwnAsync(change.AccountId, change.RequestId, ct);
        if (request is not null)
        {
            var booking = request.ReservationId is Guid id ? await bookings.FindBookingAsync(id, ct) : null;
            await relay.DeliverAsync(request.AccountId,
                ReservationProgress.From(request, booking), ct);
            return;
        }

        var cancellation = await cancellations.FindOwnAsync(change.AccountId, change.RequestId, ct);
        if (cancellation is null) return;
        await relay.DeliverCancellationAsync(cancellation.AccountId, new CancellationStatusView(
            cancellation.Id,
            cancellation.ReservationId,
            cancellation.RequestedMode,
            cancellation.State,
            cancellation.AccountCheck,
            cancellation.OutcomeCode,
            cancellation.ResolvedReason,
            cancellation.RefundRequested,
            cancellation.RestrictedUntil,
            cancellation.AdmittedAt,
            cancellation.DecidedAt,
            cancellation.CompletedAt,
            cancellation.ProgressVersion), ct);
    }
}
