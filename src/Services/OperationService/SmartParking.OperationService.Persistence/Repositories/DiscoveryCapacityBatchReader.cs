using System.Data;
using Microsoft.EntityFrameworkCore;
using SmartParking.OperationService.Application.Discovery;
using SmartParking.OperationService.Application.Reservations;
using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.OperationService.Persistence.Repositories;

internal sealed class DiscoveryCapacityBatchReader(ReservationDbContext db) : IDiscoveryCapacityBatchReader
{
    public async Task<IReadOnlyList<DiscoveryCapacityResult>> ReadAsync(IReadOnlyList<DiscoveryCapacityScope> sites,
        string category, DateTimeOffset? targetAt, ReservationInterval? requestedStay, CancellationToken ct)
    {
        ValidateScopes(sites, category, targetAt, requestedStay, ct);
        if (sites.Count == 0) return [];

        var ids = sites.Select(s => s.SiteId).ToArray();
        var tenants = sites.Select(s => s.TenantId).ToArray();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY", ct);
        var at = await db.Database.SqlQuery<DateTimeOffset>($"SELECT statement_timestamp() AS \"Value\"").SingleAsync(ct);
        var point = (requestedStay?.Start ?? targetAt ?? at).ToUniversalTime();
        if (point < at) return sites.Select(s => new DiscoveryCapacityResult(s, at, null)).ToArray();

        // These two site-keyed owner records must also reveal conflicting tenant attribution.
        var states = await db.StructureSiteStates.AsNoTracking().Where(s => ids.Contains(s.SiteId))
            .ToDictionaryAsync(s => s.SiteId, ct);
        var holds = (await db.StructureEditHolds.AsNoTracking().Where(h => ids.Contains(h.SiteId))
            .Select(h => h.SiteId).ToArrayAsync(ct)).ToHashSet();
        var purpose = AvailabilityTarget.PurposeFor(targetAt, requestedStay);
        var policies = purpose == AvailabilityEvaluationPurpose.Current ? [] : await db.Set<OperationalPolicyRow>()
            .FromSqlInterpolated($"""
                SELECT revisions.* FROM (
                    SELECT * FROM unnest({tenants}, {ids}) AS requested(tenant, site)
                    UNION ALL SELECT NULL::uuid, NULL::uuid
                ) scope CROSS JOIN LATERAL (
                    SELECT p.* FROM operational_policies p
                    WHERE p.tenant_id IS NOT DISTINCT FROM scope.tenant AND p.site_id IS NOT DISTINCT FROM scope.site
                    AND p.is_active AND p.effective_from <= {at} AND (p.effective_until IS NULL OR p.effective_until > {at})
                    LIMIT 2
                ) revisions
                """).AsNoTracking().ToArrayAsync(ct);
        var revisions = policies.ToLookup(p => (p.TenantId, p.SiteId));
        OperationalPolicyRow? One(Guid? tenant, Guid? site) =>
            revisions[(tenant, site)].Count() == 1 ? revisions[(tenant, site)].First() : null;
        var platform = One(null, null);
        var plans = sites.Select(s =>
        {
            var policy = One(s.TenantId, s.SiteId);
            bool? allowed = true;
            var stay = requestedStay is null ? null :
                DiscoveryCapacityPolicies.EffectiveStay(requestedStay, at, platform, policy, out allowed);
            var projection = purpose == AvailabilityEvaluationPurpose.Current ? null :
                DiscoveryCapacityPolicies.Duration(platform, policy, DiscoveryCapacityPolicies.Projection);
            return (Scope: s, Target: new AvailabilityTarget(purpose, category, at, point, projection, requestedStay, stay,
                requestedStay is null ? null : allowed));
        }).ToArray();

        var query = new DiscoveryFactBatchQuery(db, sites, point, plans.Select(p => p.Target.EffectiveStay?.End ?? point).ToArray());
        var visits = (await query.Sessions().ToArrayAsync(ct)).ToLookup(s => (s.TenantId, s.SiteId));
        var allocations = (await query.Allocations().ToArrayAsync(ct)).ToLookup(a => (a.TenantId, a.SiteId));
        var owners = allocations.SelectMany(g => g).Where(a => a.ReservationId.HasValue)
            .Select(a => (a.TenantId, a.SiteId, Owner: a.ReservationId!.Value)).ToHashSet();
        var unpinnedAdmissions = new HashSet<(Guid Tenant, Guid Site, Guid Owner)>();
        if (category == "CAR" && purpose == AvailabilityEvaluationPurpose.Current)
        {
            var unlocated = visits.SelectMany(g => g).Where(v => v.VehicleType == category &&
                v.CurrentSlotId is null && v.ReservationId.HasValue);
            unpinnedAdmissions.UnionWith(unlocated.Select(v => (v.TenantId, v.SiteId, v.ReservationId!.Value)));
            unpinnedAdmissions.ExceptWith(owners);
            owners.UnionWith(unpinnedAdmissions);
        }
        var reservations = await query.Bookings(owners.ToArray(), at, unpinnedAdmissions).ToArrayAsync(ct);
        // A contradictory identity must never select a policy from an arbitrary row.
        var evidence = reservations.GroupBy(r => r.Id).Where(g => g.Key != Guid.Empty && g.Count() == 1)
            .ToDictionary(g => g.Key, g => AcceptedProtectionEvidence.Read(g.Single().AcceptedOperationalPolicySnapshot));
        var references = evidence.Values.Where(e => e.Window is null && e.Platform is not null && e.Site is not null)
            .SelectMany(e => new[] { e.Platform!.Id, e.Site!.Id }).Distinct().ToArray();
        var history = references.Length == 0 ? [] : await db.Set<OperationalPolicyRow>()
            .FromSqlInterpolated($"""
                SELECT p.* FROM operational_policies p WHERE p.id = ANY({references}) AND
                ((p.site_id IS NULL AND p.tenant_id IS NULL) OR EXISTS (
                    SELECT 1 FROM unnest({tenants}, {ids}) AS scope(tenant, site)
                    WHERE p.tenant_id = scope.tenant AND p.site_id = scope.site))
                """).AsNoTracking().ToDictionaryAsync(p => p.Id, ct);
        var bookings = reservations.ToLookup(r => (r.TenantId, r.SiteId));
        var quotas = requestedStay is null ? null : (await query.Quotas(category).ToArrayAsync(ct)).ToLookup(q => (q.TenantId, q.SiteId));
        await tx.CommitAsync(ct);

        var results = new List<DiscoveryCapacityResult>(plans.Length);
        foreach (var (scope, target) in plans)
        {
            ct.ThrowIfCancellationRequested();
            var key = (scope.TenantId, scope.SiteId);
            var state = states.GetValueOrDefault(scope.SiteId);
            var limits = quotas?[key].ToArray() ?? [];
            var siteBookings = bookings[key].ToArray();
            var sessions = visits[key].ToArray();
            var pins = allocations[key].ToArray();
            results.Add(new DiscoveryCapacityResult(scope, at, DiscoveryCapacitySnapshot.Calculate(scope, target, state,
                holds.Contains(scope.SiteId), limits, siteBookings, sessions, pins, evidence, history, ct)));
        }
        return results;
    }

    internal static void ValidateScopes(IReadOnlyList<DiscoveryCapacityScope> sites, string category,
        DateTimeOffset? targetAt, ReservationInterval? requestedStay, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (category is not ("CAR" or "MOTORCYCLE") || requestedStay is not null && targetAt.HasValue &&
            requestedStay.Start != targetAt || sites.Count > 100 || sites.Sum(s => (long)s.Resources.Count) > 2048 ||
            sites.Select(s => s.SiteId).Distinct().Count() != sites.Count ||
            sites.Any(s => s.SiteId == Guid.Empty || s.TenantId == Guid.Empty || s.ConfigurationVersion == Guid.Empty))
            throw new ArgumentException("Invalid discovery batch or evaluation scope.");

        // Ordinary reads address IDs inside tenant/site. A registered model join also requires
        // unambiguous IDs across every participating owner scope.
        var modelIds = sites.Any(s => s.VisibleInventory is not null) ? new HashSet<Guid>() : null;
        var resourceCount = 0;
        foreach (var scope in sites)
        {
            if (scope.VisibleInventory?.Resources.Count > 2048 || scope.ExcludedWithPossibleOccupants?.Count > 2048)
                throw new ArgumentException("Resource inventory exceeds the discovery read limit.");
            var siteIds = DiscoveryCapacitySnapshot.RegisteredIds(scope, category, targetAt, requestedStay, ct);
            resourceCount += siteIds.Count;
            if (resourceCount > 2048 || modelIds?.Overlaps(siteIds) == true)
                throw new ArgumentException("Duplicate site attribution or oversized discovery inventory.");
            modelIds?.UnionWith(siteIds);
        }
    }
}
