namespace SmartParking.PaymentService.Application.DTOs.Tariffs;

public sealed record SiteTariffsResponseDto(
    Guid SiteId,
    Guid TenantId,
    DateTimeOffset EvaluatedAt,
    IReadOnlyList<SiteTariffItemDto> Tariffs);
