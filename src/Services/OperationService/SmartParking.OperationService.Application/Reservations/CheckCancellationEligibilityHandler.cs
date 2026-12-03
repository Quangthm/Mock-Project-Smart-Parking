using MediatR;
using SmartParking.OperationService.Application.Common.Models.Exceptions;
using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.OperationService.Application.Reservations;

public sealed class CheckCancellationEligibilityHandler(
    ICurrentActor actor,
    IReservationBookingRepository bookings,
    IReservationAvailabilityRepository availability,
    TimeProvider clock) : IRequestHandler<CheckCancellationEligibilityQuery, CancellationEligibilityView>
{
    public async Task<CancellationEligibilityView> Handle(CheckCancellationEligibilityQuery query, CancellationToken ct)
    {
        var (_, account) = AdmissionActor.RequireDriver(actor);
        var result = await bookings.FindOwnBookingAsync(account, query.ReservationId, ct);
        if (result is null)
            throw new ReservationGateException(404, "RESERVATION_NOT_FOUND", "Reservation was not found.");

        var now = clock.GetUtcNow();
        var hasActiveSession = result.PhysicalSessionState is "ACTIVE" or "PENDING_PAYMENT" or "OVERSTAYED";
        var evaluation = CancellationEligibilityEvaluator.Evaluate(result.Reservation, hasActiveSession, now);

        var prior = await availability.ReadCancellationsAsync(account, now.AddDays(-2), now, ct);
        var restrictedUntil = prior
            .Where(e => e.RestrictedUntil.HasValue && e.RestrictedUntil.Value > now)
            .Select(e => e.RestrictedUntil)
            .DefaultIfEmpty()
            .Max();

        return new CancellationEligibilityView(
            result.Reservation.Id,
            result.Reservation.Status,
            evaluation.Eligible,
            evaluation.BlockedReasonCode,
            evaluation.BlockedReasonMessage,
            evaluation.EffectiveMode,
            evaluation.FacilityFailureEligible,
            evaluation.FacilityFailureEarnedAt,
            evaluation.RefundEligible,
            evaluation.RefundCutoffAt,
            evaluation.RefundTermsSummary,
            restrictedUntil.HasValue && restrictedUntil.Value > now,
            restrictedUntil);
    }
}
