using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.OperationService.Tests.Cancellations;

public sealed class CancellationRestrictionCalculatorTests
{
    private static readonly DateTimeOffset LocalDay = new(2026, 12, 2, 0, 0, 0, TimeSpan.FromHours(7));
    private static readonly Guid AccountId = Guid.NewGuid();

    private static DateTimeOffset AtLocal(int hour, int minute) =>
        LocalDay.AddHours(hour).AddMinutes(minute).ToUniversalTime();

    private static ReservationCancellationEvidence Evidence(Guid reservationId, DateTimeOffset at, string reason, DateTimeOffset? restrictedUntil) =>
        ReservationCancellationEvidence.Record(Guid.NewGuid(), reservationId, AccountId, at, reason, restrictedUntil, "{}");

    private static DateTimeOffset? Compute(DateTimeOffset at, string reason, Guid reservationId, params ReservationCancellationEvidence[] prior) =>
        CancellationRestrictionCalculator.Compute(
            at, reason, reservationId, prior,
            rapidCount: 2,
            rapidWindowMinutes: 15,
            rapidRestrictionMinutes: 180,
            dailyLimit: 5,
            cancellationTimezone: "Asia/Ho_Chi_Minh");

    [Fact]
    public void SrsExample1_TwoCancellationsWithin15MinutesTrigger3HourRestriction()
    {
        var first = Evidence(Guid.NewGuid(), AtLocal(10, 0), "VOLUNTARY", null);
        var restrictedUntil = Compute(AtLocal(10, 12), "VOLUNTARY", Guid.NewGuid(), first);

        Assert.Equal(AtLocal(13, 12), restrictedUntil);
    }

    [Fact]
    public void SrsExample2_ThirdQualifyingCancellationExtendsAndRetryDoesNotExtendAgain()
    {
        var res1 = Guid.NewGuid();
        var res2 = Guid.NewGuid();
        var res3 = Guid.NewGuid();
        var e1 = Evidence(res1, AtLocal(10, 0), "VOLUNTARY", null);
        var e2 = Evidence(res2, AtLocal(10, 12), "VOLUNTARY", AtLocal(13, 12));

        var at1020 = Compute(AtLocal(10, 20), "VOLUNTARY", res3, e1, e2);
        Assert.Equal(AtLocal(13, 20), at1020);

        // Retry of the same reservation cancellation returns stored restriction without extending.
        var e3 = Evidence(res3, AtLocal(10, 20), "VOLUNTARY", at1020);
        var retry = Compute(AtLocal(10, 22), "VOLUNTARY", res3, e1, e2, e3);
        Assert.Equal(AtLocal(13, 20), retry);
    }

    [Fact]
    public void SrsExample3_FifthDailyAt1600RestrictsUntilLocalMidnight()
    {
        var prior = new[]
        {
            Evidence(Guid.NewGuid(), AtLocal(8, 0), "VOLUNTARY", null),
            Evidence(Guid.NewGuid(), AtLocal(10, 0), "VOLUNTARY", null),
            Evidence(Guid.NewGuid(), AtLocal(12, 0), "VOLUNTARY", null),
            Evidence(Guid.NewGuid(), AtLocal(14, 0), "VOLUNTARY", null)
        };

        var fifth = Compute(AtLocal(16, 0), "VOLUNTARY", Guid.NewGuid(), prior);
        Assert.Equal(LocalDay.AddDays(1).ToUniversalTime(), fifth);
    }

    [Fact]
    public void SrsExample4_FifthDailyAt2300WithRapidTriggerRestrictsUntil0200NextDay()
    {
        var prior = new[]
        {
            Evidence(Guid.NewGuid(), AtLocal(8, 0), "VOLUNTARY", null),
            Evidence(Guid.NewGuid(), AtLocal(10, 0), "VOLUNTARY", null),
            Evidence(Guid.NewGuid(), AtLocal(12, 0), "VOLUNTARY", null),
            Evidence(Guid.NewGuid(), AtLocal(22, 50), "VOLUNTARY", null)
        };

        var fifth = Compute(AtLocal(23, 0), "VOLUNTARY", Guid.NewGuid(), prior);
        Assert.Equal(LocalDay.AddDays(1).AddHours(2).ToUniversalTime(), fifth);
    }

    [Fact]
    public void SrsExample5_ExistingReservationWhileRestrictedCountsOnceAndPreservesActiveRestriction()
    {
        var prior = new[]
        {
            Evidence(Guid.NewGuid(), AtLocal(10, 0), "VOLUNTARY", null),
            Evidence(Guid.NewGuid(), AtLocal(10, 12), "VOLUNTARY", AtLocal(13, 12))
        };

        // Cancelling a 3rd booking at 12:00 (no new rapid/daily trigger) preserves the existing 13:12 restriction.
        var third = Compute(AtLocal(12, 0), "VOLUNTARY", Guid.NewGuid(), prior);
        Assert.Equal(AtLocal(13, 12), third);
    }

    [Fact]
    public void FacilityFailureAndAdminCorrectionNeverTriggerRestriction()
    {
        var prior = new[]
        {
            Evidence(Guid.NewGuid(), AtLocal(10, 0), "VOLUNTARY", null),
            Evidence(Guid.NewGuid(), AtLocal(10, 5), "FACILITY_FAILURE", null)
        };

        Assert.Null(Compute(AtLocal(10, 10), "FACILITY_FAILURE", Guid.NewGuid(), prior));
        Assert.Null(Compute(AtLocal(10, 10), "ADMIN_CORRECTION", Guid.NewGuid(), prior));
        // Only 1 prior VOLUNTARY exists (FACILITY_FAILURE excluded), so this 2nd VOLUNTARY triggers rapid rule.
        Assert.Equal(AtLocal(13, 10), Compute(AtLocal(10, 10), "VOLUNTARY", Guid.NewGuid(), prior));
    }
}
