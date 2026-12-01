using MediatR;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.Common.Interfaces.Services;
using SmartParking.OperationService.Application.Incidents.DTOs;

namespace SmartParking.OperationService.Application.Incidents.Queries;

public sealed class ListReservationConflictsQueryHandler(
    IOperatorIdentityClient identity,
    ISiteSlotStatusReader slotReader,
    IConflictLookupRepository lookup)
    : IRequestHandler<ListReservationConflictsQuery, IReadOnlyList<ReservationConflictDto>>
{
    public async Task<IReadOnlyList<ReservationConflictDto>> Handle(ListReservationConflictsQuery request, CancellationToken ct)
    {
        var scope = await identity.RequireSiteAsync(request.SiteId, ct);
        var slots = await slotReader.ReadSiteSlotsAsync(request.SiteId, ct);
        var reservations = await lookup.ListSiteReservationsAsync(scope.TenantId, request.SiteId, ct);
        var activeSessions = await lookup.ListActiveSiteSessionsAsync(scope.TenantId, request.SiteId, ct);
        var activeAllocations = await lookup.ListActiveSiteAllocationsAsync(scope.TenantId, request.SiteId, ct);

        var slotMap = slots.ToDictionary(s => s.SlotId);
        var occupiedBySessionSlots = activeSessions
            .Where(s => s.CurrentSlotId.HasValue)
            .GroupBy(s => s.CurrentSlotId!.Value)
            .ToDictionary(g => g.Key, g => g.ToArray());

        var conflicts = new List<ReservationConflictDto>();
        foreach (var reservation in reservations.Where(r => r.Status is "CONFIRMED" or "ALLOCATED"))
        {
            var claimedSlotId = reservation.ActiveClaimSlotId ?? reservation.TargetSlotId;
            if (!claimedSlotId.HasValue || claimedSlotId.Value == Guid.Empty)
                continue;

            var endWindow = reservation.ClaimEndTime ?? reservation.ExpectedEndTime;
            string? reason = null;

            if (!slotMap.TryGetValue(claimedSlotId.Value, out var currentSlot))
            {
                reason = "SLOT_MISSING_FROM_FACILITY";
            }
            else if (currentSlot.PhysicalState is "UNKNOWN")
            {
                reason = "SLOT_PHYSICAL_STATE_UNKNOWN";
            }
            else if (currentSlot.PhysicalState is "MAINTENANCE" or "UNAVAILABLE")
            {
                reason = $"SLOT_{currentSlot.PhysicalState}";
            }
            else if (occupiedBySessionSlots.TryGetValue(claimedSlotId.Value, out var sessionsOnSlot) &&
                     sessionsOnSlot.Any(s => s.ReservationId != reservation.Id))
            {
                reason = "SLOT_OCCUPIED_BY_OTHER_SESSION";
            }
            else if (currentSlot.PhysicalState == "OCCUPIED" &&
                     (!occupiedBySessionSlots.TryGetValue(claimedSlotId.Value, out var ownSessions) ||
                      ownSessions.All(s => s.ReservationId != reservation.Id)))
            {
                reason = "SLOT_PHYSICALLY_OCCUPIED";
            }
            else if (reservations.Any(other =>
                         other.Id != reservation.Id &&
                         (other.ActiveClaimSlotId ?? other.TargetSlotId) == claimedSlotId.Value &&
                         other.ExpectedStartTime < endWindow &&
                         (other.ClaimEndTime ?? other.ExpectedEndTime) > reservation.ExpectedStartTime))
            {
                reason = "OVERLAPPING_RESERVATION_CLAIM";
            }

            if (reason is null)
                continue;

            var alternatives = slots
                .Where(s =>
                    s.SlotId != claimedSlotId.Value &&
                    string.Equals(s.SupportedVehicleType, reservation.VehicleType, StringComparison.OrdinalIgnoreCase) &&
                    s.PhysicalState == "AVAILABLE" &&
                    !occupiedBySessionSlots.ContainsKey(s.SlotId) &&
                    !reservations.Any(other =>
                        other.Id != reservation.Id &&
                        (other.ActiveClaimSlotId ?? other.TargetSlotId) == s.SlotId &&
                        other.ExpectedStartTime < endWindow &&
                        (other.ClaimEndTime ?? other.ExpectedEndTime) > reservation.ExpectedStartTime) &&
                    !activeAllocations.Any(a =>
                        a.ReservationId != reservation.Id &&
                        a.SlotId == s.SlotId &&
                        a.AllocatedStartTime < endWindow &&
                        a.AllocatedEndTime > reservation.ExpectedStartTime))
                .Select(s => new CompatibleAlternativeSlotDto(
                    s.SlotId, s.SlotCode, s.SupportedVehicleType, s.PhysicalState, s.ReservationState))
                .ToArray();

            conflicts.Add(new ReservationConflictDto(
                reservation.Id,
                reservation.SiteId,
                reservation.TargetSlotId,
                reservation.ActiveClaimSlotId,
                reservation.VehicleType,
                reservation.Status,
                reason,
                reservation.Version,
                reservation.ExpectedStartTime,
                reservation.ExpectedEndTime,
                alternatives));
        }

        return conflicts;
    }
}
