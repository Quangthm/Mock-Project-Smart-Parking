using MediatR;
using SmartParking.OperationService.Application.Common.Models.Exceptions;

namespace SmartParking.OperationService.Application.Reservations;

public sealed class ReadCancellationReceiptHandler(
    ICurrentActor actor,
    IReservationCancellationRequestRepository requests) : IRequestHandler<ReadCancellationReceiptQuery, CancellationStatusView>
{
    public async Task<CancellationStatusView> Handle(ReadCancellationReceiptQuery query, CancellationToken ct)
    {
        var (_, account) = AdmissionActor.RequireDriver(actor);
        var request = await requests.FindOwnAsync(account, query.RequestId, ct);
        if (request is null)
            throw new ReservationGateException(404, "CANCELLATION_REQUEST_NOT_FOUND", "Cancellation request was not found.");

        return new CancellationStatusView(
            request.Id,
            request.ReservationId,
            request.RequestedMode,
            request.State,
            request.AccountCheck,
            request.OutcomeCode,
            request.ResolvedReason,
            request.RefundRequested,
            request.RestrictedUntil,
            request.AdmittedAt,
            request.DecidedAt,
            request.CompletedAt,
            request.ProgressVersion);
    }
}
