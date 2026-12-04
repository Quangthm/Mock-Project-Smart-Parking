using SmartParking.OperationService.Domain.Entities;

namespace SmartParking.OperationService.Domain.Reservations;

public static class CancellationEligibilityEvaluator
{
    public const int VoluntaryRefundCutoffMinutes = 15;
    public const string DefaultVoluntaryTermsSummary =
        "Non-refundable deposit applies if cancelled within 15 minutes of reservation start time.";
    public const string FacilityFailureTermsSummary =
        "Eligible for full applicable refund of verified collected funds due to facility failure.";
    public const string NoDepositTermsSummary =
        "No collected deposit applies to this reservation.";

    public static CancellationEligibilityEvaluation Evaluate(
        ReservationRow reservation,
        bool hasActivePhysicalSession,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(reservation);

        var utcNow = now.ToUniversalTime();
        var facilityFailureEligible = reservation.FacilityFailureEarnedAt is DateTimeOffset earned &&
                                      utcNow >= earned &&
                                      !hasActivePhysicalSession &&
                                      reservation.Status is "PENDING_PAYMENT" or "CONFIRMED" or "ALLOCATED";

        var cutoffAt = reservation.ExpectedStartTime.AddMinutes(-VoluntaryRefundCutoffMinutes).ToUniversalTime();

        if (reservation.Status == "PARKING" || hasActivePhysicalSession)
        {
            return new(false, "CANNOT_CANCEL_PARKING",
                "An active parked session cannot be cancelled as an unused reservation.",
                null, false, reservation.FacilityFailureEarnedAt, false, cutoffAt,
                TermsSummary(reservation, false, false));
        }

        if (reservation.Status is not ("PENDING_PAYMENT" or "CONFIRMED" or "ALLOCATED"))
        {
            var (code, message) = reservation.Status switch
            {
                "CANCELLED" => ("ALREADY_CANCELLED", "This reservation has already been cancelled."),
                "COMPLETED" => ("BOOKING_COMPLETED", "A completed reservation cannot be cancelled."),
                "EXPIRED" => ("BOOKING_EXPIRED", "This reservation hold has already expired."),
                "NO_SHOW" => ("NO_SHOW_RECORDED", "This reservation has already been marked as no-show."),
                _ => ("RESERVATION_CLOSED", "This reservation is no longer open for cancellation.")
            };

            return new(false, code, message, null, false, reservation.FacilityFailureEarnedAt,
                false, cutoffAt, TermsSummary(reservation, false, false));
        }

        var mode = facilityFailureEligible ? "FACILITY_FAILURE" : "VOLUNTARY";
        var hasCollectedDeposit = reservation.DepositAmount is > 0 && reservation.CollectionId.HasValue;
        var refundEligible = hasCollectedDeposit &&
                             (mode == "FACILITY_FAILURE" || utcNow < cutoffAt);

        return new(
            true,
            null,
            null,
            mode,
            facilityFailureEligible,
            reservation.FacilityFailureEarnedAt,
            refundEligible,
            cutoffAt,
            TermsSummary(reservation, facilityFailureEligible, hasCollectedDeposit));
    }

    private static string TermsSummary(
        ReservationRow reservation,
        bool facilityFailureEligible,
        bool hasCollectedDeposit)
    {
        if (facilityFailureEligible)
            return FacilityFailureTermsSummary;
        if (!hasCollectedDeposit && reservation.DepositAmount is null or <= 0)
            return NoDepositTermsSummary;
        return DefaultVoluntaryTermsSummary;
    }
}
