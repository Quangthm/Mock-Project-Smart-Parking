namespace SmartParking.IoTService.Application.Assistant.Chat;

public sealed record ReadToolOptions(bool Vehicles = false, bool Reservations = false, bool Search = false, int SearchMaxAgeSeconds = 0, int SearchSkewSeconds = 0);
