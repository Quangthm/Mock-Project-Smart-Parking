using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SmartParking.PaymentService.Application.Common.Interfaces.Ports;
using SmartParking.PaymentService.Domain.Pricing;

namespace SmartParking.PaymentService.Persistence.Adapters;

public class TariffPersistenceAdapter : IParkingTariffPort
{
    private readonly PaymentDbContext _dbContext;
    private readonly ILogger<TariffPersistenceAdapter> _logger;
    private readonly TimeProvider _clock;

    public TariffPersistenceAdapter(
        PaymentDbContext dbContext,
        ILogger<TariffPersistenceAdapter> logger,
        TimeProvider? clock = null)
    {
        _dbContext = dbContext;
        _logger = logger;
        _clock = clock ?? TimeProvider.System;
    }

    public async Task<PricingPolicySnapshot?> GetActivePolicyAsync(
        Guid tenantId,
        Guid siteId,
        PricingVehicleType vehicleType,
        CancellationToken cancellationToken = default)
    {
        var vehicleTypeStr = vehicleType.ToString();
        var now = _clock.GetUtcNow();

        _logger.LogDebug(
            "Querying active tariff for TenantId: {TenantId}, SiteId: {SiteId}, VehicleType: {VehicleType}",
            tenantId, siteId, vehicleTypeStr);

        var tariff = await _dbContext.Tariffs
            .AsNoTracking()
            .Where(t => (tenantId == Guid.Empty || t.TenantId == tenantId) &&
                        t.SiteId == siteId &&
                        t.VehicleType == vehicleTypeStr &&
                        t.IsActive &&
                        t.DeletedAt == null)
            .OrderByDescending(t => t.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (tariff == null)
        {
            _logger.LogWarning(
                "No active/non-deleted tariff found in PaymentDb for TenantId: {TenantId}, SiteId: {SiteId}, VehicleType: {VehicleType}",
                tenantId, siteId, vehicleTypeStr);
            return null;
        }

        var revisions = await _dbContext.PolicyRevisions
            .AsNoTracking()
            .Where(p => p.PolicyId == tariff.Id && p.PolicyType == "TARIFF")
            .OrderByDescending(p => p.EffectiveFrom)
            .ThenByDescending(p => p.RevisionNumber)
            .ToListAsync(cancellationToken);

        if (revisions.Count == 0)
        {
            _logger.LogInformation(
                "Resolved legacy tariff without PolicyRevisions from PaymentDb. TariffId: {TariffId}, Name: {TariffName}",
                tariff.Id, tariff.Name);
            return TariffSnapshotParser.Parse(tariff, policyVersion: 1);
        }

        var effectiveRevision = revisions.FirstOrDefault(p =>
            p.EffectiveFrom <= now &&
            (p.EffectiveTo == null || now < p.EffectiveTo));

        if (effectiveRevision == null)
        {
            _logger.LogWarning(
                "Tariff {TariffId} has {RevisionCount} revision(s), but none is effective at {Now}.",
                tariff.Id, revisions.Count, now);
            return null;
        }

        _logger.LogInformation(
            "Resolved effective tariff from PaymentDb. TariffId: {TariffId}, Name: {TariffName}, PolicyVersion (Revision): {PolicyVersion}",
            tariff.Id, tariff.Name, effectiveRevision.RevisionNumber);

        return TariffSnapshotParser.Parse(tariff, effectiveRevision);
    }
}
