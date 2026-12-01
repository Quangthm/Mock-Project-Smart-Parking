namespace SmartParking.IoTService.Application.Assistant.Chat;

public sealed record ReservationSummary(Guid Id, Guid SiteId, ReservationVehicle? Vehicle, DateTimeOffset StartAt,
    DateTimeOffset EndAt, string Status, DateTimeOffset AsOf);
