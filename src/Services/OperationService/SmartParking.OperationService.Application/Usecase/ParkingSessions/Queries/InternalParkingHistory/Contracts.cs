namespace SmartParking.OperationService.Application.Usecase.ParkingSessions.Queries.InternalParkingHistory;

public sealed record InternalParkingHistoryRequest(
    Guid AccountId,
    string Status,
    IReadOnlyList<InternalRegistrationPeriod> Vehicles);

public sealed record InternalRegistrationPeriod(
    Guid VehicleId,
    string CanonicalPlate,
    string VehicleType,
    DateTimeOffset RegisteredAt,
    DateTimeOffset? RemovedAt);

public sealed record InternalParkingHistorySession(
    Guid ParkingSessionId,
    Guid SiteId,
    string RecordedPlate,
    string VehicleType,
    string Classification,
    Guid? ReservationId,
    DateTimeOffset EntryTime,
    DateTimeOffset? ExitTime,
    string Status);
