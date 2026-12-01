namespace SmartParking.IoTService.Application.Assistant.Chat;

public sealed record ReservationDetail(ReservationSummary Reservation, DateTimeOffset AsOf);
