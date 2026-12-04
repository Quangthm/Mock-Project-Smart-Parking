namespace SmartParking.IoTService.Application.Assistant.Chat;

public sealed record ParkingSummary(Guid SiteId, string Name, string Address, decimal Latitude, decimal Longitude,
    double DistanceMeters, string LotType, string[] SupportedVehicleTypes, ParkingAvailability Availability,
    ParkingPrice? Price, SearchTimes SourceAsOf, SearchFields FieldStatus);
