using MediatR;
using SmartParking.OperationService.Application.Common.Models.Exceptions;
using SmartParking.OperationService.Application.Reservations;

namespace SmartParking.OperationService.Application.Passes;

public sealed class ReadPassSubscriptionStatusHandler(
    ICurrentActor actor,
    IPassSubscriptionRequestRepository requests) : IRequestHandler<ReadPassSubscriptionStatusQuery, PassSubscriptionStatus>
{
    public async Task<PassSubscriptionStatus> Handle(ReadPassSubscriptionStatusQuery query, CancellationToken ct)
    {
        var (_, accountId) = AdmissionActor.RequireDriver(actor);
        var request = await requests.FindOwnAsync(accountId, query.RequestId, ct)
            ?? throw new ReservationGateException(404, "PASS_SUBSCRIPTION_NOT_FOUND", "The pass subscription request was not found.");
        return new(request.Id, request.State, request.Code, request.PaymentOrderId,
            request.PaymentOrderExpiresAt, request.ActiveAt, request.ExpireAt);
    }
}
