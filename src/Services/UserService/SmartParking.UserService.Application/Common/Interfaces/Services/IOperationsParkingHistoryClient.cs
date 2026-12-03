namespace UserService.Application.Common.Interfaces.Services;

public sealed record OperationsParkingSession(
    Guid ParkingSessionId,
    Guid SiteId,
    string RecordedPlate,
    string VehicleType,
    string Classification,
    Guid? ReservationId,
    DateTimeOffset EntryTime,
    DateTimeOffset? ExitTime,
    string Status);

public sealed record OperationsParkingHistoryRequest(
    Guid AccountId,
    string Status,
    IReadOnlyList<OperationsRegistrationPeriod> Vehicles);

public sealed record OperationsRegistrationPeriod(
    Guid VehicleId,
    string CanonicalPlate,
    string VehicleType,
    DateTimeOffset RegisteredAt,
    DateTimeOffset? RemovedAt);

public interface IOperationsParkingHistoryClient
{
    Task<IReadOnlyList<OperationsParkingSession>> ReadAsync(
        OperationsParkingHistoryRequest request,
        CancellationToken ct);
}
