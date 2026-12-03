namespace SmartParking.IoTService.Application.Assistant.Chat;

public interface IPublicParkingSearch
{
    Task<ParkingSearchPage> Search(ParkingSearch query, CancellationToken ct);
}
