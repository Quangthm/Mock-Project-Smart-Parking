using System.Security.Cryptography;
using System.Text;
using MediatR;
using Microsoft.Extensions.Options;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.Common.Models.Exceptions;
using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.OperationService.Application.Reservations;

public sealed class AdmitCancellationRequestHandler(
    ICurrentActor actor,
    IReservationCancellationRequestRepository requests,
    IReservationBookingRepository bookings,
    IUnitOfWork work,
    ICancellationSagaStarter starter,
    IOptions<ReservationAdmissionOptions> options) : IRequestHandler<AdmitCancellationRequestCommand, CancellationReceipt>
{
    public async Task<CancellationReceipt> Handle(AdmitCancellationRequestCommand command, CancellationToken ct)
    {
        var (user, account) = AdmissionActor.RequireDriver(actor);
        var modeToken = command.Request?.ReasonMode?.Trim().ToUpperInvariant() ?? "AUTO";
        var fingerprint = Convert.ToHexString(SHA256.HashData(
            Encoding.UTF8.GetBytes($"{command.ReservationId:D}:{modeToken}")));

        await using var transaction = await work.BeginTransactionAsync(ct);
        await requests.LockAdmissionAsync(account, command.ReservationId, command.IdempotencyKey, ct);
        var prior = await requests.FindByKeyAsync(account, command.ReservationId, command.IdempotencyKey, ct);
        if (prior is not null)
        {
            if (prior.Fingerprint != fingerprint)
                throw new ReservationGateException(409, "IDEMPOTENCY_KEY_REUSED", "The key is bound to another cancellation request.");

            return new CancellationReceipt(prior.Id, prior.ReservationId, prior.State, prior.OutcomeCode, 3);
        }

        var booking = await bookings.FindOwnBookingAsync(account, command.ReservationId, ct);
        if (booking is null)
            throw new ReservationGateException(404, "RESERVATION_NOT_FOUND", "Reservation was not found.");

        var now = await bookings.DatabaseNowAsync(ct);
        var hasActiveSession = booking.PhysicalSessionState is "ACTIVE" or "PENDING_PAYMENT" or "OVERSTAYED";
        var evaluation = CancellationEligibilityEvaluator.Evaluate(booking.Reservation, hasActiveSession, now);
        if (!evaluation.Eligible)
            throw new ReservationGateException(409, evaluation.BlockedReasonCode!, evaluation.BlockedReasonMessage!);

        var requestedMode = modeToken switch
        {
            "FACILITY_FAILURE" when !evaluation.FacilityFailureEligible =>
                throw new ReservationGateException(409, "FACILITY_FAILURE_NOT_ELIGIBLE", "This reservation does not have an active facility-failure right."),
            "FACILITY_FAILURE" => "FACILITY_FAILURE",
            "VOLUNTARY" => "VOLUNTARY",
            _ => evaluation.EffectiveMode!
        };

        var request = ReservationCancellationRequest.Admit(
            command.ReservationId,
            user,
            account,
            command.IdempotencyKey,
            requestedMode,
            fingerprint,
            now,
            TimeSpan.FromSeconds(options.Value.OverallTimeoutSeconds));

        requests.Add(request);
        await starter.StartAsync(request.Id, request.OverallDeadline, ct);
        await work.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new CancellationReceipt(request.Id, request.ReservationId, request.State, null, 3);
    }
}
