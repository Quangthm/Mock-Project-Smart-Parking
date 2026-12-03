using Microsoft.EntityFrameworkCore;
using SmartParking.PaymentService.Application;

namespace SmartParking.PaymentService.Persistence.Adapters;

public sealed class DiscoveryPriceSource(PaymentDbContext db) : IDiscoveryPriceSource
{
    public async Task<(IReadOnlyList<DiscoveryRevision> Revisions, bool GlobalFallback, IReadOnlySet<Guid> TenantFallbacks)> Read(
        DiscoveryPriceQuery query, IReadOnlyDictionary<Guid, Guid> bindings, CancellationToken ct)
    {
        var siteIds = bindings.Keys.ToArray();
        var instant = query.StartAt ?? query.At;
        var end = query.EndAt;
        var tariffs = db.Tariffs.AsNoTracking().Where(tariff =>
            tariff.IsActive && tariff.DeletedAt == null && tariff.VehicleType == query.VehicleType);
        var revisions = db.PolicyRevisions.AsNoTracking().Where(r => r.PolicyType == "TARIFF");
        var rows = await (from tariff in tariffs
                          where siteIds.Contains(tariff.SiteId)
                          join revision in revisions
                              on tariff.Id equals revision.PolicyId into versions
                          from revision in versions.DefaultIfEmpty()
                          select new
                          {
                              tariff.SiteId,
                              tariff.TenantId,
                              TariffId = tariff.Id,
                              Revision = revision == null ? 0 : revision.RevisionNumber,
                              Scope = revision == null ? "" : revision.ScopeType,
                              ScopeId = revision == null ? null : revision.ScopeId,
                              From = revision == null ? tariff.CreatedAt : revision.EffectiveFrom,
                              To = revision == null ? null : revision.EffectiveTo,
                              PolicyJson = revision == null ? null : revision.PolicyValuesJson
                          })
            .Take(4097).ToArrayAsync(ct);
        if (rows.Length > 4096) throw DiscoveryPriceFailure.InvalidPolicy();
        // Keep the missing-revision marker in memory so PostgreSQL never coerces an empty string to JSONB.
        var siteRevisions = rows.Select(row => new DiscoveryRevision(row.SiteId, row.TenantId, row.TariffId,
            row.Revision, row.Scope, row.ScopeId, row.From, row.To, row.PolicyJson ?? "")).ToArray();

        // A fallback is only an existence check for sites lacking a local revision. Distinct scopes
        // keep unrelated tariff histories out of the requested-site row budget.
        var localSites = rows.Where(row => (end.HasValue ? row.From < end : row.From <= instant) &&
                                           (row.To is null || row.To > instant)).Select(row => row.SiteId).ToHashSet();
        var fallbackTenants = bindings.Where(pair => !localSites.Contains(pair.Key)).Select(pair => pair.Value).Distinct().ToArray();
        if (fallbackTenants.Length == 0) return (siteRevisions, false, new HashSet<Guid>());
        var fallbacks = await (from tariff in tariffs
                               join revision in revisions on tariff.Id equals revision.PolicyId
                               where (revision.ScopeType == "GLOBAL" || revision.ScopeType == "TENANT" &&
                                      revision.ScopeId == tariff.TenantId && fallbackTenants.Contains(tariff.TenantId)) &&
                                     (end.HasValue ? revision.EffectiveFrom < end : revision.EffectiveFrom <= instant) &&
                                     (revision.EffectiveTo == null || revision.EffectiveTo > instant)
                               select revision.ScopeType == "GLOBAL" ? (Guid?)null : tariff.TenantId)
            .Distinct().ToArrayAsync(ct);
        return (siteRevisions, fallbacks.Contains(null), fallbacks.OfType<Guid>().ToHashSet());
    }
}
