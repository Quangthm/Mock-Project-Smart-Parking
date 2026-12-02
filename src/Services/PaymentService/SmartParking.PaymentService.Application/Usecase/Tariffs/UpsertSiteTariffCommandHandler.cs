using MediatR;
using SmartParking.PaymentService.Application.Common.Interfaces.Persistence;
using SmartParking.PaymentService.Application.Common.Interfaces.Ports;
using SmartParking.PaymentService.Application.DTOs.Tariffs;
using SmartParking.PaymentService.Domain.Entities;
using SmartParking.PaymentService.Domain.Exceptions;
using SmartParking.PaymentService.Domain.Pricing;

namespace SmartParking.PaymentService.Application.Usecase.Tariffs;

public sealed class UpsertSiteTariffCommandHandler(
    IOwnerSiteAccessPort siteAccessPort,
    ISiteTariffRepository repository,
    TimeProvider clock) : IRequestHandler<UpsertSiteTariffCommand, UpsertSiteTariffResponseDto>
{
    private static readonly TimeSpan PastEffectiveSkewTolerance = TimeSpan.FromMinutes(1);

    public async Task<UpsertSiteTariffResponseDto> Handle(
        UpsertSiteTariffCommand command,
        CancellationToken ct)
    {
        var scope = await siteAccessPort.ValidateOwnerSiteAsync(command.SiteId, ct);
        var req = command.Request;

        var vehicleTypeEnum = SiteTariffRuleCodec.ParseVehicleTypeOrThrow(command.VehicleType);
        var vehicleType = vehicleTypeEnum.ToString();

        var graceMinutes = req.FreeParkingGraceMinutes ?? SiteTariffRuleCodec.DefaultGraceMinutes;
        if (graceMinutes < 0)
        {
            throw new PricingDomainException(
                "INVALID_PRICING_POLICY",
                "freeParkingGraceMinutes cannot be negative.",
                "freeParkingGraceMinutes");
        }

        var timeZoneId = string.IsNullOrWhiteSpace(req.TimeZoneId)
            ? SiteTariffRuleCodec.DefaultTimeZoneId
            : req.TimeZoneId.Trim();
        ParkingPricingCalculator.ValidateTimeZone(timeZoneId);

        var roundingMode = SiteTariffRuleCodec.ParseRoundingModeOrThrow(req.RoundingMode);
        var (_, normalizedBlocks) = SiteTariffRuleCodec.ParseAndValidateTimeBlocks(req.TimeBlocks);

        var now = clock.GetUtcNow();
        DateTimeOffset effectiveFrom;
        bool isScheduled;

        if (req.EffectiveFrom.HasValue)
        {
            var requestedUtc = req.EffectiveFrom.Value.ToUniversalTime();
            if (requestedUtc < now - PastEffectiveSkewTolerance)
            {
                throw new PaymentDomainException(
                    "INVALID_EFFECTIVE_FROM",
                    "effectiveFrom cannot be in the past.",
                    "effectiveFrom");
            }

            if (requestedUtc <= now)
            {
                effectiveFrom = now;
                isScheduled = false;
            }
            else
            {
                effectiveFrom = requestedUtc;
                isScheduled = true;
            }
        }
        else
        {
            effectiveFrom = now;
            isScheduled = false;
        }

        var rulesJson = SiteTariffRuleCodec.SerializeRulesJson(
            timeZoneId,
            roundingMode,
            graceMinutes,
            normalizedBlocks);

        await using var tx = await repository.BeginTransactionAsync(command.SiteId, vehicleType, ct);

        var tariff = await repository.GetActiveTariffForUpdateAsync(command.SiteId, vehicleType, ct);
        int nextRevisionNumber;
        DateTimeOffset? nextEffectiveTo = null;

        if (tariff is null)
        {
            nextRevisionNumber = 1;
            var tariffName = string.IsNullOrWhiteSpace(req.Name)
                ? $"{vehicleType} Tariff"
                : req.Name.Trim();

            tariff = new Tariff
            {
                Id = Guid.NewGuid(),
                TenantId = scope.TenantId,
                SiteId = command.SiteId,
                Name = tariffName,
                VehicleType = vehicleType,
                FreeParkingGraceMinutes = graceMinutes,
                TariffRulesJson = rulesJson,
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now
            };

            await repository.AddTariffAsync(tariff, ct);
        }
        else
        {
            var existingRevisions = await repository.GetRevisionsForUpdateAsync(tariff.Id, ct);

            var duplicateScheduled = existingRevisions.Any(r =>
                r.EffectiveFrom == effectiveFrom &&
                (r.EffectiveTo == null || r.EffectiveTo > r.EffectiveFrom));
            if (duplicateScheduled)
            {
                throw new PaymentDomainException(
                    "SCHEDULED_REVISION_CONFLICT",
                    "A tariff revision already exists for the specified effectiveFrom timestamp.",
                    "effectiveFrom");
            }

            foreach (var existing in existingRevisions)
            {
                if (existing.EffectiveFrom < effectiveFrom &&
                    (existing.EffectiveTo == null || existing.EffectiveTo > effectiveFrom))
                {
                    existing.EffectiveTo = effectiveFrom;
                }
            }

            nextEffectiveTo = existingRevisions
                .Where(r => r.EffectiveFrom > effectiveFrom &&
                            (r.EffectiveTo == null || r.EffectiveTo > r.EffectiveFrom))
                .Select(r => (DateTimeOffset?)r.EffectiveFrom)
                .Min();

            nextRevisionNumber = existingRevisions.Count > 0
                ? existingRevisions.Max(r => r.RevisionNumber) + 1
                : 1;

            if (!string.IsNullOrWhiteSpace(req.Name))
            {
                tariff.Name = req.Name.Trim();
            }

            if (!isScheduled)
            {
                tariff.FreeParkingGraceMinutes = graceMinutes;
                tariff.TariffRulesJson = rulesJson;
            }

            tariff.UpdatedAt = now;
        }

        var revision = new PolicyRevision
        {
            Id = Guid.NewGuid(),
            PolicyId = tariff.Id,
            PolicyType = "TARIFF",
            RevisionNumber = nextRevisionNumber,
            EffectiveFrom = effectiveFrom,
            EffectiveTo = nextEffectiveTo,
            ScopeType = "SITE",
            ScopeId = command.SiteId,
            PolicyValuesJson = rulesJson,
            CreatedBy = scope.UserId,
            CreatedAt = now
        };

        await repository.AddRevisionAsync(revision, ct);
        await repository.SaveChangesAsync(ct);

        if (tx is not null)
        {
            await tx.CommitAsync(ct);
        }

        return new UpsertSiteTariffResponseDto(
            TariffId: tariff.Id,
            SiteId: tariff.SiteId,
            TenantId: tariff.TenantId,
            VehicleType: tariff.VehicleType,
            Name: tariff.Name,
            IsScheduled: isScheduled,
            Revision: SiteTariffRuleCodec.ToRevisionDto(tariff, revision));
    }
}
