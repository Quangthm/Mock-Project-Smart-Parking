namespace SmartParking.IoTService.Application.Assistant.Chat;

public sealed record ParkingCard(string Type, ParkingSummary Parking, DateTimeOffset AsOf,
    DateTimeOffset? StartAt = null, DateTimeOffset? EndAt = null, string? VehicleType = null);
