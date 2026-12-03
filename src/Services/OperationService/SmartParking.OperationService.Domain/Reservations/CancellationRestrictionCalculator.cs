namespace SmartParking.OperationService.Domain.Reservations;

public static class CancellationRestrictionCalculator
{
    public static DateTimeOffset? Compute(
        DateTimeOffset cancelledAt,
        string reason,
        Guid reservationId,
        IReadOnlyList<ReservationCancellationEvidence> existingEvidence,
        EffectiveReservationPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(existingEvidence);
        ArgumentNullException.ThrowIfNull(policy);

        return Compute(
            cancelledAt,
            reason,
            reservationId,
            existingEvidence,
            policy.Values["RAPID_CANCELLATION_COUNT"],
            policy.Values["RAPID_CANCELLATION_WINDOW"],
            policy.Values["RAPID_CANCELLATION_RESTRICTION_DURATION"],
            policy.Values["DAILY_CANCELLATION_LIMIT"],
            policy.CancellationTimezone);
    }

    public static DateTimeOffset? Compute(
        DateTimeOffset cancelledAt,
        string reason,
        Guid reservationId,
        IReadOnlyList<ReservationCancellationEvidence> existingEvidence,
        int rapidCount,
        int rapidWindowMinutes,
        int rapidRestrictionMinutes,
        int dailyLimit,
        string cancellationTimezone)
    {
        ArgumentNullException.ThrowIfNull(existingEvidence);

        var utcCancelledAt = cancelledAt.ToUniversalTime();
        if (reason != "VOLUNTARY")
            return null;

        var existingForReservation = existingEvidence.FirstOrDefault(e => e.ReservationId == reservationId);
        if (existingForReservation is not null)
            return existingForReservation.RestrictedUntil;

        var priorVoluntary = existingEvidence
            .Where(e => e.Reason == "VOLUNTARY" && e.ReservationId != reservationId)
            .ToArray();

        DateTimeOffset? candidate = existingEvidence
            .Where(e => e.RestrictedUntil.HasValue && e.RestrictedUntil.Value > utcCancelledAt)
            .Select(e => e.RestrictedUntil!.Value.ToUniversalTime())
            .DefaultIfEmpty()
            .Max();
        if (candidate == default)
            candidate = null;

        var windowStart = utcCancelledAt.AddMinutes(-rapidWindowMinutes);
        var rapidCountIncludingCurrent = priorVoluntary.Count(e =>
            e.CancelledAt >= windowStart && e.CancelledAt <= utcCancelledAt) + 1;
        if (rapidCount > 0 && rapidRestrictionMinutes > 0 && rapidCountIncludingCurrent >= rapidCount)
        {
            var rapidUntil = utcCancelledAt.AddMinutes(rapidRestrictionMinutes);
            candidate = MaxNullable(candidate, rapidUntil);
        }

        var zone = ResolveTimeZone(cancellationTimezone);
        var localNow = TimeZoneInfo.ConvertTime(utcCancelledAt, zone);
        var localDayStart = new DateTimeOffset(localNow.Date, localNow.Offset).ToUniversalTime();
        var nextLocalMidnight = new DateTimeOffset(localNow.Date.AddDays(1), localNow.Offset).ToUniversalTime();
        var dailyCountIncludingCurrent = priorVoluntary.Count(e =>
            e.CancelledAt >= localDayStart && e.CancelledAt <= utcCancelledAt) + 1;
        if (dailyLimit > 0 && dailyCountIncludingCurrent >= dailyLimit && nextLocalMidnight > utcCancelledAt)
        {
            candidate = MaxNullable(candidate, nextLocalMidnight);
        }

        return candidate > utcCancelledAt ? candidate : null;
    }

    private static DateTimeOffset MaxNullable(DateTimeOffset? left, DateTimeOffset right) =>
        left.HasValue && left.Value > right ? left.Value : right;

    private static TimeZoneInfo ResolveTimeZone(string timeZoneId)
    {
        if (!string.IsNullOrWhiteSpace(timeZoneId))
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
            }
            catch (TimeZoneNotFoundException) when (timeZoneId == "Asia/Ho_Chi_Minh")
            {
                return TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time");
            }
        }
        return TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time");
    }
}
