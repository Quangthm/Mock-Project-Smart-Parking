using MediatR;
using SmartParking.PaymentService.Application.DTOs.Tariffs;

namespace SmartParking.PaymentService.Application.Usecase.Tariffs;

public sealed record GetSiteTariffsQuery(
    Guid SiteId,
    string? VehicleType,
    DateTimeOffset? At) : IRequest<SiteTariffsResponseDto>;
