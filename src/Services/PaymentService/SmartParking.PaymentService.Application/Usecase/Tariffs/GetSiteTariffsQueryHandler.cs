using MediatR;
using SmartParking.PaymentService.Application.Common.Interfaces.Persistence;
using SmartParking.PaymentService.Application.Common.Interfaces.Ports;
using SmartParking.PaymentService.Application.DTOs.Tariffs;

namespace SmartParking.PaymentService.Application.Usecase.Tariffs;

public sealed class GetSiteTariffsQueryHandler(
    IOwnerSiteAccessPort siteAccessPort,
    ISiteTariffRepository repository,
    TimeProvider clock) : IRequestHandler<GetSiteTariffsQuery, SiteTariffsResponseDto>
{
    public async Task<SiteTariffsResponseDto> Handle(GetSiteTariffsQuery query, CancellationToken ct)
    {
        var scope = await siteAccessPort.ValidateOwnerSiteAsync(query.SiteId, ct);

        string? normalizedVehicleType = null;
        if (!string.IsNullOrWhiteSpace(query.VehicleType))
        {
            normalizedVehicleType = SiteTariffRuleCodec.ParseVehicleTypeOrThrow(query.VehicleType).ToString();
        }

        var evaluatedAt = query.At ?? clock.GetUtcNow();
        var tariffs = await repository.GetActiveTariffsBySiteAsync(query.SiteId, normalizedVehicleType, ct);

        // Keep latest active tariff per vehicleType if multiple rows exist historically.
        var latestByVehicle = tariffs
            .GroupBy(t => t.VehicleType, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.OrderByDescending(t => t.CreatedAt).First())
            .OrderBy(t => t.VehicleType, StringComparer.Ordinal)
            .ToArray();

        var policyIds = latestByVehicle.Select(t => t.Id).ToArray();
        var allRevisions = await repository.GetRevisionsByPolicyIdsAsync(policyIds, ct);
        var revisionsByPolicy = allRevisions
            .GroupBy(r => r.PolicyId)
            .ToDictionary(g => g.Key, g => g.ToArray());

        var items = new List<SiteTariffItemDto>(latestByVehicle.Length);
        foreach (var tariff in latestByVehicle)
        {
            if (!revisionsByPolicy.TryGetValue(tariff.Id, out var policyRevisions) || policyRevisions.Length == 0)
            {
                items.Add(new SiteTariffItemDto(
                    TariffId: tariff.Id,
                    SiteId: tariff.SiteId,
                    TenantId: tariff.TenantId,
                    VehicleType: tariff.VehicleType,
                    Name: tariff.Name,
                    ActiveRevision: SiteTariffRuleCodec.ToLegacyRevisionDto(tariff),
                    ScheduledRevisions: [],
                    UpdatedAt: tariff.UpdatedAt));
                continue;
            }

            var activeRev = policyRevisions
                .Where(r => r.EffectiveFrom <= evaluatedAt &&
                            (r.EffectiveTo == null || evaluatedAt < r.EffectiveTo))
                .OrderByDescending(r => r.EffectiveFrom)
                .ThenByDescending(r => r.RevisionNumber)
                .FirstOrDefault();

            var scheduledRevs = policyRevisions
                .Where(r => r.EffectiveFrom > evaluatedAt &&
                            (r.EffectiveTo == null || r.EffectiveTo > r.EffectiveFrom))
                .OrderBy(r => r.EffectiveFrom)
                .ThenByDescending(r => r.RevisionNumber)
                .Select(r => SiteTariffRuleCodec.ToRevisionDto(tariff, r))
                .ToArray();

            items.Add(new SiteTariffItemDto(
                TariffId: tariff.Id,
                SiteId: tariff.SiteId,
                TenantId: tariff.TenantId,
                VehicleType: tariff.VehicleType,
                Name: tariff.Name,
                ActiveRevision: activeRev is null ? null : SiteTariffRuleCodec.ToRevisionDto(tariff, activeRev),
                ScheduledRevisions: scheduledRevs,
                UpdatedAt: tariff.UpdatedAt));
        }

        return new SiteTariffsResponseDto(
            SiteId: scope.SiteId,
            TenantId: scope.TenantId,
            EvaluatedAt: evaluatedAt,
            Tariffs: items);
    }
}
