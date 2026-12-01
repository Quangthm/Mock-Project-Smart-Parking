namespace SmartParking.IoTService.Application.Assistant.Chat;

public interface IOwnerReadTools
{
    Task<ParkingSearchPage> Search(ParkingSearch query, string? cursor, CancellationToken ct);
    Task<VehicleSummary[]> Vehicles(CancellationToken ct);
    Task<ReservationPage> Reservations(DateTimeOffset? from, DateTimeOffset? to, string? cursor, CancellationToken ct);
    Task<ReservationDetail> Detail(Guid id, CancellationToken ct);
}
