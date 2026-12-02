namespace SmartParking.PaymentService.Application.DTOs.Tariffs;

public sealed record UpsertSiteTariffRequest(
    string? Name,
    int? FreeParkingGraceMinutes,
    string? TimeZoneId,
    string? RoundingMode,
    DateTimeOffset? EffectiveFrom,
    IReadOnlyList<TariffTimeBlockDto> TimeBlocks);
