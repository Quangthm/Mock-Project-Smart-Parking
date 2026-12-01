namespace SmartParking.IoTService.Application.Assistant.Chat;

public sealed record ParkingSearchPage(ParkingSummary[] Items, string? NextCursor, DateTimeOffset AsOf);
