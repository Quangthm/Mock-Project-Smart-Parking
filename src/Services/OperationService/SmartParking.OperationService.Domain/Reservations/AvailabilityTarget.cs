namespace SmartParking.OperationService.Domain.Reservations;

// An effective stay includes its prospective booking buffer exactly once.
public sealed record AvailabilityTarget(string VehicleType, DateTimeOffset EvaluatedAt, DateTimeOffset TargetAt,
    TimeSpan? OccupancyValidity, ReservationInterval? EffectiveStay = null);
