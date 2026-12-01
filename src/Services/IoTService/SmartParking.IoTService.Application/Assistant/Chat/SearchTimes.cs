namespace SmartParking.IoTService.Application.Assistant.Chat;

public sealed record SearchTimes(DateTimeOffset? Facility, DateTimeOffset? Operations, DateTimeOffset? Payment);
