namespace SmartParking.IoTService.Application.Assistant.Chat;

public sealed record ReservationPage(ReservationSummary[] Items, string? NextCursor, DateTimeOffset AsOf);
