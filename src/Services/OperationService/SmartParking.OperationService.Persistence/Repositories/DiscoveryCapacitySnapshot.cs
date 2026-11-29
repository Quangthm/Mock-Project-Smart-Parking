using SmartParking.OperationService.Application.Discovery;
using SmartParking.OperationService.Application.Reservations;
using SmartParking.OperationService.Domain.Entities;
using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.OperationService.Persistence.Repositories;

internal static class DiscoveryCapacitySnapshot
{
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
        if (!scope.PhysicallyOccupied.SetEquals(physicallyLocated)) return null;
        if (sessions.Select(v => v.Id).Distinct().Count() != sessions.Length) return null;
        var quota = limits.Length > 1 ? -1 : limits.SingleOrDefault()?.MaxReservationQuota;
        var windows = new Dictionary<(Guid, Guid), TimeSpan?>();
        var facts = new ReservationAvailabilityFacts(siteBookings, sessions, pins, quota)
        {
            AcceptedProtectionWindows = siteBookings.ToDictionary(r => r.Id,
                r => DiscoveryCapacityPolicies.Accepted(r, evidence[r.Id], history, windows))
        };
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
