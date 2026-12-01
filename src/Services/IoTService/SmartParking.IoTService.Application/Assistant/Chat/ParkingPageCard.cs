namespace SmartParking.IoTService.Application.Assistant.Chat;

public sealed record ParkingPageCard(string Type, string? NextCursor, Guid SearchMessageId, DateTimeOffset AsOf);
