namespace SmartParking.OperationService.Domain.Reservations;

public sealed record AvailabilityTarget(AvailabilityEvaluationPurpose Purpose, string VehicleType,
    DateTimeOffset EvaluatedAt, DateTimeOffset TargetAt, TimeSpan? OccupancyValidity,
    ReservationInterval? RequestedStay = null, ReservationInterval? EffectiveStay = null, bool? BookingWindowAllowed = null)
{
    public bool IsInterval => Purpose == AvailabilityEvaluationPurpose.Interval;

    internal void Validate()
    {
        if (!Enum.IsDefined(Purpose) || VehicleType is not ("CAR" or "MOTORCYCLE") ||
            Purpose == AvailabilityEvaluationPurpose.Current && TargetAt != EvaluatedAt ||
            IsInterval != (RequestedStay is not null) || RequestedStay is not null && RequestedStay.Start != TargetAt ||
            EffectiveStay is not null && (RequestedStay is null || EffectiveStay.Start != TargetAt || EffectiveStay.End < RequestedStay.End) ||
            !IsInterval && BookingWindowAllowed.HasValue)
            throw new ArgumentException("Inconsistent availability purpose or time window.");
    }

    internal DateTimeOffset? ProjectionHorizon()
    {
        if (OccupancyValidity is not { } validity || validity < TimeSpan.Zero) return null;
        return validity > DateTimeOffset.MaxValue - EvaluatedAt
            ? DateTimeOffset.MaxValue : EvaluatedAt.ToUniversalTime().Add(validity);
    }

    public static AvailabilityEvaluationPurpose PurposeFor(DateTimeOffset? point, ReservationInterval? stay) =>
        stay is not null ? AvailabilityEvaluationPurpose.Interval :
        point.HasValue ? AvailabilityEvaluationPurpose.FuturePoint : AvailabilityEvaluationPurpose.Current;
}
