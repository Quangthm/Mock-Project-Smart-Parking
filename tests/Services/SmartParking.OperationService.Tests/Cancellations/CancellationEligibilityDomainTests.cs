using SmartParking.OperationService.Domain;
using SmartParking.OperationService.Domain.Entities;
using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.OperationService.Tests.Cancellations;

public sealed class CancellationEligibilityDomainTests
{
    private static readonly DateTimeOffset BaseNow = new(2026, 12, 2, 8, 0, 0, TimeSpan.Zero);

    private static ReservationRow CreatePaidBooking(DateTimeOffset start, bool settled = true)
    {
        var row = ReservationRow.PrepareQuote(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "51A12345",
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "PAYOS",
            start,
            start.AddHours(2),
            start.AddHours(2),
            BaseNow,
            BaseNow.AddMinutes(10),
            50_000m,
            0m,
            50_000m,
            "VND",
            "{}",
            Guid.NewGuid(),
            BaseNow.AddMinutes(5),
            "tariff-1",
            "cov-0",
            false);

        if (settled)
        {
            row.BindCollection(Guid.NewGuid(), Guid.NewGuid(), "fp-1");
            row.ConfirmPaid(BaseNow.AddMinutes(1));
        }

        return row;
    }

    [Theory]
    [InlineData("PENDING_PAYMENT", false)]
    [InlineData("CONFIRMED", true)]
    [InlineData("ALLOCATED", true)]
    public void FutureBookingsAreEligibleAndRespectVoluntaryRefundCutoff(string status, bool settled)
    {
        var start = BaseNow.AddHours(2);
        var booking = CreatePaidBooking(start, settled);
        booking.Status = status;

        var beforeCutoff = CancellationEligibilityEvaluator.Evaluate(booking, hasActivePhysicalSession: false, start.AddMinutes(-16));
        Assert.True(beforeCutoff.Eligible);
        Assert.Equal("VOLUNTARY", beforeCutoff.EffectiveMode);
        Assert.Equal(settled, beforeCutoff.RefundEligible);

        var atCutoff = CancellationEligibilityEvaluator.Evaluate(booking, hasActivePhysicalSession: false, start.AddMinutes(-15));
        Assert.True(atCutoff.Eligible);
        Assert.False(atCutoff.RefundEligible);
    }

    [Fact]
    public void ParkingVisitCannotBeCancelledAsUnusedBooking()
    {
        var booking = CreatePaidBooking(BaseNow.AddHours(1));
        booking.EnterParking();

        var eval = CancellationEligibilityEvaluator.Evaluate(booking, hasActivePhysicalSession: true, BaseNow.AddHours(1));
        Assert.False(eval.Eligible);
        Assert.Equal("CANNOT_CANCEL_PARKING", eval.BlockedReasonCode);
        Assert.False(eval.RefundEligible);

        var ex = Assert.Throws<GateTransitionException>(() => booking.Cancel(BaseNow.AddHours(1)));
        Assert.Equal("CANNOT_CANCEL_PARKING", ex.Code);
    }

    [Theory]
    [InlineData("CANCELLED", "ALREADY_CANCELLED")]
    [InlineData("COMPLETED", "BOOKING_COMPLETED")]
    [InlineData("EXPIRED", "BOOKING_EXPIRED")]
    [InlineData("NO_SHOW", "NO_SHOW_RECORDED")]
    [InlineData("UNFULFILLABLE", "RESERVATION_CLOSED")]
    public void TerminalStatusesReturnExplicitBlockReason(string status, string expectedCode)
    {
        var booking = CreatePaidBooking(BaseNow.AddHours(2));
        booking.Status = status;

        var eval = CancellationEligibilityEvaluator.Evaluate(booking, hasActivePhysicalSession: false, BaseNow);
        Assert.False(eval.Eligible);
        Assert.Equal(expectedCode, eval.BlockedReasonCode);
    }

    [Fact]
    public void EarnedFacilityFailureRightSurvivesRecoveryAndAllowsRefundWithin15Minutes()
    {
        var start = BaseNow.AddHours(1);
        var booking = CreatePaidBooking(start, settled: true);
        booking.RecordFacilityFailureEligibility(start.AddMinutes(-15), "UNFULFILLED_AT_DEADLINE");

        // Even after slot recovery and within 5 minutes of start, facility-failure right stays exercisable until PARKING.
        var eval = CancellationEligibilityEvaluator.Evaluate(booking, hasActivePhysicalSession: false, start.AddMinutes(-5));
        Assert.True(eval.Eligible);
        Assert.True(eval.FacilityFailureEligible);
        Assert.Equal("FACILITY_FAILURE", eval.EffectiveMode);
        Assert.True(eval.RefundEligible);
    }

    [Fact]
    public void CancellationRequestFencesInvalidAttemptAndRequiresAllowedBeforeCompletion()
    {
        var request = ReservationCancellationRequest.Admit(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            "VOLUNTARY", "fp", BaseNow, TimeSpan.FromSeconds(15));

        Assert.Throws<InvalidOperationException>(() =>
            request.CompleteCancelled("VOLUNTARY", false, null, BaseNow.AddSeconds(1)));

        // Wrong attempt number or stale attempt ID is rejected.
        Assert.False(request.AcceptAccountDecision(request.AttemptId, 2, Guid.NewGuid(), BaseNow.AddSeconds(1), true, BaseNow.AddSeconds(1)));
        Assert.False(request.AcceptAccountDecision(Guid.NewGuid(), 1, Guid.NewGuid(), BaseNow.AddSeconds(1), true, BaseNow.AddSeconds(1)));

        // Late decision at/after OverallDeadline is rejected.
        Assert.False(request.AcceptAccountDecision(request.AttemptId, 1, Guid.NewGuid(), BaseNow.AddSeconds(15), true, BaseNow.AddSeconds(15)));

        // Valid Allowed advances to FINALIZING, then CompleteCancelled succeeds.
        Assert.True(request.AcceptAccountDecision(request.AttemptId, 1, Guid.NewGuid(), BaseNow.AddSeconds(2), true, BaseNow.AddSeconds(2)));
        Assert.Equal("FINALIZING", request.State);

        request.CompleteCancelled("VOLUNTARY", true, null, BaseNow.AddSeconds(3));
        Assert.Equal("CANCELLED", request.State);
        Assert.True(request.RefundRequested);
    }
}
