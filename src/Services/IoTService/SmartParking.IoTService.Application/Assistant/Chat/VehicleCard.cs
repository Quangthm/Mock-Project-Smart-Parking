namespace SmartParking.IoTService.Application.Assistant.Chat;

public sealed record VehicleCard(string Type, VehicleSummary[] Items, DateTimeOffset AsOf, bool Truncated);
