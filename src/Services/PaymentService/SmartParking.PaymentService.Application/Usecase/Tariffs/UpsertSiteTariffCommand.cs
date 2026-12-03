using MediatR;
using SmartParking.PaymentService.Application.DTOs.Tariffs;

namespace SmartParking.PaymentService.Application.Usecase.Tariffs;

public sealed record UpsertSiteTariffCommand(
    Guid SiteId,
    string VehicleType,
    UpsertSiteTariffRequest Request) : IRequest<UpsertSiteTariffResponseDto>;
