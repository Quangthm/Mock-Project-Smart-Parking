using MediatR;
using SmartParking.PaymentService.Application.DTOs.Tariffs;

namespace SmartParking.PaymentService.Application.Usecase.Tariffs;

public sealed record GetSiteTariffRevisionsQuery(
    Guid SiteId,
    string VehicleType) : IRequest<IReadOnlyList<TariffRevisionDto>>;
