namespace SmartParking.PaymentService.Application.DTOs.Tariffs;

public sealed record TariffRevisionDto(
    Guid RevisionId,
    int RevisionNumber,
    DateTimeOffset EffectiveFrom,
    DateTimeOffset? EffectiveTo,
    int FreeParkingGraceMinutes,
    string TimeZoneId,
    string RoundingMode,
    IReadOnlyList<TariffTimeBlockDto> TimeBlocks,
    Guid CreatedBy,
    DateTimeOffset CreatedAt);
