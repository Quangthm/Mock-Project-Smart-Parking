namespace SmartParking.IoTService.Application.Assistant.Chat;

internal sealed record SearchTimeRange(DateTimeOffset? Start, DateTimeOffset? End, string? Problem = null);
