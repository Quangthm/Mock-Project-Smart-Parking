namespace SmartParking.IoTService.Application.Assistant.Chat;

public sealed record ReservationPageCard(string Type, string? NextCursor, DateTimeOffset? From, DateTimeOffset? To, DateTimeOffset AsOf);
