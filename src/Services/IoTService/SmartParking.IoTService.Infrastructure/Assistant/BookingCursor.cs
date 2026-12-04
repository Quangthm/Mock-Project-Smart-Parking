namespace SmartParking.IoTService.Infrastructure.Assistant;

internal sealed record BookingCursor(Guid Account, DateTimeOffset? From, DateTimeOffset? To, DateTimeOffset CreatedAt, Guid Id);
