namespace SmartParking.IoTService.Application.Assistant.Chat;

public sealed record ParkingPrice(string Kind, long AmountVnd, string BillingUnit, int PolicyVersion, DateTimeOffset AsOf);
