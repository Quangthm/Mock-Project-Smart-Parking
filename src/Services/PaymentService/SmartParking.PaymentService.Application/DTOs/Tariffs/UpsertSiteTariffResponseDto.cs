namespace SmartParking.PaymentService.Application.DTOs.Tariffs;

public sealed record UpsertSiteTariffResponseDto(
    Guid TariffId,
    Guid SiteId,
    Guid TenantId,
    string VehicleType,
    string Name,
    bool IsScheduled,
    TariffRevisionDto Revision);
