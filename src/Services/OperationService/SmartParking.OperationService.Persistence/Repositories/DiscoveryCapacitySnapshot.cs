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
        var ordinary = new HashSet<Guid>();
        foreach (var resource in scope.Resources)
        {
            ct.ThrowIfCancellationRequested();
            if (resource.SlotId == Guid.Empty || !ordinary.Add(resource.SlotId) ||
                resource.CompatibleCategories.Count != 1 || !resource.CompatibleCategories.Contains(category))
                throw new ArgumentException("Invalid ordinary resource identity or category.");
            if (inventory is not null && (resource.Eligible != true || resource.FixedBackup))
                throw new ArgumentException("Combined scope requires established ordinary members.");
        }
        var excluded = scope.ExcludedWithPossibleOccupants;
        if (excluded is not null && (excluded.Contains(Guid.Empty) || excluded.Overlaps(ordinary)))
            throw new ArgumentException("Contradictory excluded resource identity.");
        if (inventory is null)
        {
            if (excluded is not null) ordinary.UnionWith(excluded);
            return ordinary;
        }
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
            var knownExcluded = row.VehicleType is not null && row.VehicleType != category || row.Eligible == false || row.FixedBackup == true;
            var inOrdinary = ordinary.Contains(row.SlotId);
            if (inOrdinary && knownExcluded || knownOrdinary &&
                (excluded?.Contains(row.SlotId) == true || scope.InventoryComplete && !inOrdinary))
                throw new ArgumentException("Ordinary and visible membership evidence disagree.");
        }
        visible.UnionWith(ordinary);
        if (excluded is not null) visible.UnionWith(excluded);
        return visible;
    }

    internal static AvailabilityCalculation? Calculate(DiscoveryCapacityScope scope, AvailabilityTarget target,
        bool? allowed, StructureSiteStateRow? state, bool held, ReservationQuotaConfig[] limits,
        ReservationRow[] siteBookings, ParkingSessionRow[] sessions, SlotAllocationRow[] pins,
        IReadOnlyDictionary<Guid, AcceptedProtectionEvidence> evidence, IReadOnlyDictionary<Guid, OperationalPolicyRow> history,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        bool Outside(Guid tenant, Guid site) => tenant != scope.TenantId || site != scope.SiteId;
        if (held || allowed is null || state is not null && Outside(state.TenantId, state.SiteId) ||
            siteBookings.Length > DiscoveryFactBatchQuery.SiteFactLimit || sessions.Length > DiscoveryFactBatchQuery.SiteFactLimit ||
            pins.Length > DiscoveryFactBatchQuery.SiteFactLimit || siteBookings.Any(r => Outside(r.TenantId, r.SiteId)) ||
            sessions.Any(v => Outside(v.TenantId, v.SiteId) || v.EntryTime > target.EvaluatedAt) ||
            pins.Any(a => Outside(a.TenantId, a.SiteId)) || limits.Any(q => Outside(q.TenantId, q.SiteId) || q.VehicleType != target.VehicleType))
            return null;

        var candidates = scope.Resources.Select(r => r.SlotId).ToHashSet();
        var physicallyLocated = sessions.Where(v => v.CurrentSlotId is Guid slot && candidates.Contains(slot))
            .Select(v => v.CurrentSlotId!.Value);
        if (scope.PhysicallyOccupied?.SetEquals(physicallyLocated) != true) return null;
        if (sessions.Select(v => v.Id).Distinct().Count() != sessions.Length) return null;
        var quota = limits.Length > 1 ? -1 : limits.SingleOrDefault()?.MaxReservationQuota;
        var windows = new Dictionary<(Guid, Guid), TimeSpan?>();
        var facts = new ReservationAvailabilityFacts(siteBookings, sessions, pins, quota)
        {
            AcceptedProtectionWindows = siteBookings.ToDictionary(r => r.Id,
                r => DiscoveryCapacityPolicies.Accepted(r, evidence[r.Id], history, windows))
        };
        // Only ordinary membership reaches reconciliation, entitlement correlation and G/W/B.
        var resources = state is { Active: false } ? scope.Resources.Select(r => r with { Eligible = false }).ToArray() : scope.Resources;
        var calculation = facts.Calculate(target, resources, scope.InventoryComplete, ct);
        if (calculation.WalkInAdmissibleCount.HasValue && sessions.Any(v => v.CurrentSlotId is null && v.VehicleType == "CAR"))
        {
            // An excluded bay can hide occupation without contributing ordinary stock.
            var located = sessions.Where(v => v.CurrentSlotId.HasValue).GroupBy(v => v.CurrentSlotId!.Value)
                .Where(g => g.Count() == 1).Select(g => g.Key).ToHashSet();
            var uncertainLifecycle = sessions.Any(v => v.CurrentSlotId is null && v.VehicleType == "CAR" &&
                v.SessionStatus is not ("ACTIVE" or "PENDING_PAYMENT" or "OVERSTAYED"));
            if (uncertainLifecycle || scope.ExcludedWithPossibleOccupants?.IsSubsetOf(located) == false)
                calculation = calculation with { WalkInAdmissibleCount = null };
        }
        return allowed == false ? calculation with { BookableCount = 0 } : calculation;
    }
}
