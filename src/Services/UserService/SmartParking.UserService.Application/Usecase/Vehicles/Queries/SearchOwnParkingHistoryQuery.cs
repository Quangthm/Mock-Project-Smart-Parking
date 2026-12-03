using MediatR;

namespace UserService.Application.Usecase.Vehicles;

public sealed record SearchOwnParkingHistoryRequest(
    IReadOnlyList<Guid>? VehicleIds,
    string? Status,
    int Page = 1,
    int PageSize = 20);

public sealed record DriverParkingHistoryPage(
    IReadOnlyList<DriverParkingHistoryItem> Items,
    int Page,
    int PageSize,
    int TotalCount,
    bool HasMore);

public sealed record DriverParkingHistoryItem(
    Guid Id,
    Guid? ReservationId,
    Guid SiteId,
    string Plate,
    string VehicleType,
    string Classification,
    DateTimeOffset EntryTime,
    DateTimeOffset? ExitTime,
    string Status,
    TimeSpan? Duration);

public sealed record SearchOwnParkingHistoryQuery(SearchOwnParkingHistoryRequest Request)
    : IRequest<DriverParkingHistoryPage>;
