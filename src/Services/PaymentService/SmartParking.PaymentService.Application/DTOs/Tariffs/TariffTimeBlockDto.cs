namespace SmartParking.PaymentService.Application.DTOs.Tariffs;

public sealed record TariffTimeBlockDto(
    string BlockCode,
    string StartTime,
    string EndTime,
    long RatePerHourVnd);
