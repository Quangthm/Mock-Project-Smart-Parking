namespace SmartParking.PaymentService.Application.DTOs.Tariffs;

public sealed record SiteTariffItemDto(
    Guid TariffId,
    Guid SiteId,
    Guid TenantId,
    string VehicleType,
    string Name,
    TariffRevisionDto? ActiveRevision,
    IReadOnlyList<TariffRevisionDto> ScheduledRevisions,
    DateTimeOffset UpdatedAt);
