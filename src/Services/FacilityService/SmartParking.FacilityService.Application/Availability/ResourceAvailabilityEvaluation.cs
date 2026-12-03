namespace SmartParking.FacilityService.Application.Availability;

/// <summary>
/// Discriminated evaluation mode payload for the .3b binding contract.
/// </summary>
public sealed record ResourceAvailabilityEvaluation(
    ResourceAvailabilityEvaluationMode Mode,
    DateTimeOffset? TargetAt = null,
    DateTimeOffset? StartAt = null,
    DateTimeOffset? EndAt = null)
{
    public static ResourceAvailabilityEvaluation Current() =>
        new(ResourceAvailabilityEvaluationMode.Current);

    public static ResourceAvailabilityEvaluation FuturePoint(DateTimeOffset targetAt) =>
        new(ResourceAvailabilityEvaluationMode.FuturePoint, TargetAt: targetAt.ToUniversalTime());

    public static ResourceAvailabilityEvaluation Interval(DateTimeOffset startAt, DateTimeOffset endAt)
    {
        var startUtc = startAt.ToUniversalTime();
        var endUtc = endAt.ToUniversalTime();
        if (endUtc <= startUtc)
            throw new ArgumentException("Interval endAt must be strictly greater than startAt.", nameof(endAt));

        return new(ResourceAvailabilityEvaluationMode.Interval, StartAt: startUtc, EndAt: endUtc);
    }
}
