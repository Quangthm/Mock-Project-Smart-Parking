namespace SmartParking.IoTService.Application.Assistant.Chat;

public sealed record ParkingAvailability(string Kind, int? AvailableCount, DateTimeOffset? AsOf, string? Reason,
    int? MinimumAvailableCount = null, string? CountQuality = null);
