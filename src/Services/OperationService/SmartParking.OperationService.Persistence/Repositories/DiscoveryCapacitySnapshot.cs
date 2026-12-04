using SmartParking.OperationService.Application.Discovery;
using SmartParking.OperationService.Application.Reservations;
using SmartParking.OperationService.Domain.Entities;
using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.OperationService.Persistence.Repositories;

internal static class DiscoveryCapacitySnapshot
{
    // Validate the two owner populations before reading Operations facts. An ID can occur in both.
    internal static HashSet<Guid> RegisteredIds(DiscoveryCapacityScope scope, string category,
        DateTimeOffset? targetAt, ReservationInterval? requestedStay, CancellationToken ct)
    {
        var inventory = scope.VisibleInventory;
        var ordinary = new Dictionary<Guid, NamedCapacityResource>();
        foreach (var resource in scope.Resources)
        {
            ct.ThrowIfCancellationRequested();
            if (resource.SlotId == Guid.Empty || !ordinary.TryAdd(resource.SlotId, resource) ||
                resource.CompatibleCategories.Count != 1 || !resource.CompatibleCategories.Contains(category))
                throw new ArgumentException("Invalid ordinary resource identity or category.");
        }
        if (inventory is null) return ordinary.Keys.ToHashSet();
        if (inventory.TenantId != scope.TenantId || inventory.SiteId != scope.SiteId ||
            inventory.ConfigurationVersion != scope.ConfigurationVersion || inventory.FacilityObservedAt == default ||
            inventory.FacilityObservedAt != scope.FacilityObservedAt ||
            inventory.RequestedCategory != category || inventory.TargetAt != (requestedStay?.Start ?? targetAt) ||
            inventory.RequestedStay != requestedStay)
            throw new ArgumentException("Visible inventory belongs to a different owner scope or target.");
        var visible = new HashSet<Guid>();
        foreach (var row in inventory.Resources)
        {
            ct.ThrowIfCancellationRequested();
            if (row.SlotId == Guid.Empty || !visible.Add(row.SlotId) || row.VehicleType is not (null or "CAR" or "MOTORCYCLE"))
                throw new ArgumentException("Invalid visible resource identity or category.");
            var knownOrdinary = row.VehicleType == category && row.Eligible == true && row.FixedBackup == false;
            if (ordinary.TryGetValue(row.SlotId, out var member))
            {
                var eligible = requestedStay is null ? member.EligibleAtPoint : member.EligibleThroughoutRequestedStay;
                if (row.VehicleType is not null && row.VehicleType != category ||
                    row.FixedBackup.HasValue && member.FixedBackup.HasValue && row.FixedBackup != member.FixedBackup ||
                    row.Eligible.HasValue && eligible.HasValue && row.Eligible != eligible)
                    throw new ArgumentException("Conflicting structural evidence for a registered resource.");
            }
            else if (knownOrdinary && (requestedStay is null ? scope.PointStockComplete : scope.StayStockComplete))
                throw new ArgumentException("Established member missing from complete ordinary stock.");
        }
        visible.UnionWith(ordinary.Keys);
        return visible;
    }

    // Certify the whole union before parsing a snapshot or requesting a historical revision.
    internal static Dictionary<Guid, AcceptedProtectionEvidence>? ReadEvidence(ReservationRow[] bookings, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (!ReservationAvailabilityFacts.ValidReservationPopulation(bookings)) return null;
        var evidence = new Dictionary<Guid, AcceptedProtectionEvidence>(bookings.Length);
        foreach (var row in bookings)
        {
            ct.ThrowIfCancellationRequested();
            evidence.Add(row.Id, AcceptedProtectionEvidence.Read(row.AcceptedOperationalPolicySnapshot));
        }
        return evidence;
    }

    internal static AvailabilityCalculation? Calculate(DiscoveryCapacityScope scope, AvailabilityTarget target,
        StructureSiteStateRow? state, bool held, ReservationQuotaConfig[]? limits,
        ReservationRow[]? siteBookings, ParkingSessionRow[]? sessions, SlotAllocationRow[]? pins,
        IReadOnlyDictionary<Guid, AcceptedProtectionEvidence>? evidence, IReadOnlyDictionary<Guid, OperationalPolicyRow> history,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        bool Outside(Guid tenant, Guid site) => tenant != scope.TenantId || site != scope.SiteId;
        if (held || state is not null && Outside(state.TenantId, state.SiteId) ||
            siteBookings?.Any(r => Outside(r.TenantId, r.SiteId)) == true ||
            sessions?.Any(v => Outside(v.TenantId, v.SiteId)) == true ||
            pins?.Any(a => Outside(a.TenantId, a.SiteId)) == true ||
            limits?.Any(q => Outside(q.TenantId, q.SiteId) || q.VehicleType != target.VehicleType) == true)
            return null;

        var coverage = AvailabilityCoverage.None;
        if (scope.PointStockComplete) coverage |= AvailabilityCoverage.PointStock;
        if (scope.StayStockComplete) coverage |= AvailabilityCoverage.StayStock;
        if (sessions is not null) coverage |= AvailabilityCoverage.Visits | AvailabilityCoverage.Admissions;
        if (pins is not null) coverage |= AvailabilityCoverage.Allocations;
        int? quota = null;
        if (target.IsInterval && limits is not null && (limits.Length == 0 ||
            limits.Length == 1 && limits[0].Id != Guid.Empty && limits[0].IsActive && limits[0].MaxReservationQuota >= 0))
        {
            coverage |= AvailabilityCoverage.Quota;
            quota = limits.SingleOrDefault()?.MaxReservationQuota;
        }

        var protection = new Dictionary<Guid, TimeSpan?>();
        if (siteBookings is not null && siteBookings.Length <= ReservationAvailability.AdvisoryFactLimit && evidence is not null)
        {
            var windows = new Dictionary<(Guid, Guid), TimeSpan?>();
            foreach (var row in siteBookings)
            {
                ct.ThrowIfCancellationRequested();
                if (!evidence.TryGetValue(row.Id, out var accepted)) break;
                protection[row.Id] = DiscoveryCapacityPolicies.Accepted(row, accepted, history, windows);
            }
            if (protection.Count == siteBookings.Length) coverage |= AvailabilityCoverage.Reservations;
        }
        // Raw session/allocation identity, times and sentinel checks precede indexes in facts.Calculate.
        var facts = new ReservationAvailabilityFacts(siteBookings ?? [], sessions ?? [], pins ?? [], quota)
        {
            AcceptedProtectionWindows = protection
        };
        var resources = state is { Active: false }
            ? scope.Resources.Select(r => r with { EligibleAtPoint = false, EligibleThroughoutRequestedStay = false }).ToArray()
            : scope.Resources;
        var visibleSlotIds = scope.VisibleInventory?.Resources is { Count: > 0 } visible
            ? visible.Select(row => row.SlotId) : null;
        return facts.Calculate(target, resources, coverage, ct, visibleSlotIds);
    }
}
