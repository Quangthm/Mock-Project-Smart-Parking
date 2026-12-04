namespace SmartParking.IoTService.Application.Assistant.Chat;

public sealed record ParkingSearch(decimal Latitude, decimal Longitude, string VehicleType, decimal RadiusKm,
    bool AvailableOnly, string? LotType, DateTimeOffset? StartAt, DateTimeOffset? EndAt, long? MinTotalVnd, long? MaxTotalVnd,
    string? Keyword = null, string? Sort = null)
{
    public override string ToString() => "[SEARCH PARAMETERS REDACTED]";
}
