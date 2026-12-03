using Microsoft.EntityFrameworkCore;
using SmartParking.PaymentService.Application;

namespace SmartParking.PaymentService.Persistence.Adapters;

public sealed class DiscoveryPriceSource(PaymentDbContext db) : IDiscoveryPriceSource
{
    public async Task<IReadOnlyList<DiscoveryRevision>> Read(DiscoveryPriceQuery query, IReadOnlyDictionary<Guid, Guid> bindings, CancellationToken ct)
    {
        var siteIds = bindings.Keys.ToArray();
        var tenants = bindings.Values.Distinct().ToArray();
        // One statement observes tariffs and immutable revision payloads together. Include wider-scope
        // fallback candidates even when their tariff belongs to another site in the tenant.
        var rows = await (from tariff in db.Tariffs.AsNoTracking()
                          where tariff.IsActive && tariff.DeletedAt == null && tariff.VehicleType == query.VehicleType
                          join revision in db.PolicyRevisions.Where(r => r.PolicyType == "TARIFF")
                              on tariff.Id equals revision.PolicyId into versions
                          from revision in versions.DefaultIfEmpty()
                          where siteIds.Contains(tariff.SiteId) || revision != null &&
                              (revision.ScopeType == "GLOBAL" || revision.ScopeType == "TENANT" && tenants.Contains(tariff.TenantId))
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
        return rows.Select(row => new DiscoveryRevision(row.SiteId, row.TenantId, row.TariffId,
            row.Revision, row.Scope, row.ScopeId, row.From, row.To, row.PolicyJson ?? "")).ToArray();
    }
}
