using MediatR;
using SmartParking.PaymentService.Application.Common.Interfaces.Persistence;
using SmartParking.PaymentService.Application.Common.Interfaces.Ports;
using SmartParking.PaymentService.Application.DTOs.Tariffs;

namespace SmartParking.PaymentService.Application.Usecase.Tariffs;

public sealed class GetSiteTariffRevisionsQueryHandler(
    IOwnerSiteAccessPort siteAccessPort,
    ISiteTariffRepository repository) : IRequestHandler<GetSiteTariffRevisionsQuery, IReadOnlyList<TariffRevisionDto>>
{
    public async Task<IReadOnlyList<TariffRevisionDto>> Handle(GetSiteTariffRevisionsQuery query, CancellationToken ct)
    {
        _ = await siteAccessPort.ValidateOwnerSiteAsync(query.SiteId, ct);
        var vehicleType = SiteTariffRuleCodec.ParseVehicleTypeOrThrow(query.VehicleType).ToString();

        var tariffs = await repository.GetActiveTariffsBySiteAsync(query.SiteId, vehicleType, ct);
        var tariff = tariffs.FirstOrDefault();
        if (tariff is null)
        {
            return [];
        }

        var revisions = await repository.GetRevisionsByPolicyIdsAsync([tariff.Id], ct);
        if (revisions.Count == 0)
        {
            return [SiteTariffRuleCodec.ToLegacyRevisionDto(tariff)];
        }

        return revisions
            .OrderByDescending(r => r.RevisionNumber)
            .Select(r => SiteTariffRuleCodec.ToRevisionDto(tariff, r))
            .ToArray();
    }
}
