using MediatR;
using Microsoft.Extensions.Logging;
using SmartParking.Contracts.Audit;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.Common.Interfaces.Services;
using SmartParking.OperationService.Application.Incidents.DTOs;
using SmartParking.OperationService.Domain;
using SmartParking.OperationService.Domain.Entities;
using SmartParking.OperationService.Domain.Incidents;

namespace SmartParking.OperationService.Application.Incidents.Commands;

public sealed class ExecuteManualSlotOverrideCommandHandler(
    IOperatorIdentityClient identity,
    ISiteSlotStatusReader slotReader,
    IOperationalIncidentRepository incidents,
    ISlotOverrideAuditRepository overrides,
    IConflictLookupRepository lookup,
    ISlotAllocationRepository allocations,
    IOperationsConcurrency guards,
    IUnitOfWork work,
    IOperationsAuditPublisher auditPublisher,
    TimeProvider clock,
    ILogger<ExecuteManualSlotOverrideCommandHandler> logger)
    : IRequestHandler<ExecuteManualSlotOverrideCommand, SlotOverrideAuditDto>
{
    public async Task<SlotOverrideAuditDto> Handle(ExecuteManualSlotOverrideCommand command, CancellationToken ct)
    {
        var scope = await identity.RequireSiteAsync(command.SiteId, ct);
        var req = command.Request;
        var normalizedCondition = req.ApprovedCondition.Trim().ToUpperInvariant();
        var normalizedKey = string.IsNullOrWhiteSpace(command.IdempotencyKey)
            ? null
            : command.IdempotencyKey.Trim();

        if (normalizedKey is not null)
        {
            var existing = await overrides.FindByIdempotencyKeyAsync(command.SiteId, normalizedKey, ct);
            if (existing is not null)
            {
                if (existing.TenantId != scope.TenantId ||
                    existing.SlotId != req.SlotId ||
                    existing.ApprovedCondition != normalizedCondition ||
                    existing.ReservationId != req.ReservationId ||
                    existing.SessionId != req.SessionId)
                {
                    throw new IncidentDomainException(409, "IDEMPOTENCY_PAYLOAD_MISMATCH",
                        "Idempotency-Key was already used for a different slot override payload.");
                }

                return IncidentProjectionMapper.ToDto(existing, isReplayed: true);
            }
        }

        if (req.IncidentId is { } incidentId &&
            await incidents.FindByIdAsync(scope.TenantId, command.SiteId, incidentId, ct) is null)
            throw new IncidentDomainException(404, "INCIDENT_NOT_FOUND", "Linked incident was not found at this site.");

        var slots = await slotReader.ReadSiteSlotsAsync(command.SiteId, ct);
        var targetSlot = slots.SingleOrDefault(s => s.SlotId == req.SlotId)
            ?? throw new IncidentDomainException(404, "SLOT_NOT_FOUND", "Target slot was not found at this site.");

        if (targetSlot.PhysicalState == "UNKNOWN" && normalizedCondition != SlotOverrideCondition.UnknownSlotRecovery)
            throw new IncidentDomainException(409, "UNKNOWN_SLOT_EXCLUDED",
                "Slots with UNKNOWN physical state are excluded unless verified under UNKNOWN_SLOT_RECOVERY.");

        var activeSessions = await lookup.ListActiveSiteSessionsAsync(scope.TenantId, command.SiteId, ct);
        var conflictingSession = activeSessions.FirstOrDefault(s => s.CurrentSlotId == req.SlotId && s.Id != req.SessionId);
        if (conflictingSession is not null ||
            (targetSlot.PhysicalState == "OCCUPIED" &&
             (!req.SessionId.HasValue || activeSessions.All(s => s.Id != req.SessionId.Value || s.CurrentSlotId != req.SlotId))))
        {
            throw new IncidentDomainException(409, "OCCUPIED_SLOT_NON_DISPLACEMENT",
                "Manual slot override cannot displace an already occupied vehicle or slot.");
        }

        var now = clock.GetUtcNow();
        await using var transaction = await work.BeginTransactionAsync(ct);
        await guards.LockSiteAsync(command.SiteId, ct);

        ReservationRow? reservation = null;
        if (req.ReservationId is { } reservationId)
        {
            reservation = await lookup.FindReservationByIdAsync(scope.TenantId, command.SiteId, reservationId, ct)
                ?? throw new IncidentDomainException(404, "RESERVATION_NOT_FOUND", "Reservation was not found at this site.");
            if (!string.IsNullOrWhiteSpace(reservation.NormalizedPlate))
                await guards.LockVehicleAsync(GateRules.NormalizePlate(reservation.NormalizedPlate), ct);
        }

        ParkingSessionRow? session = null;
        if (req.SessionId is { } sessionId)
        {
            session = await lookup.FindSessionByIdAsync(scope.TenantId, command.SiteId, sessionId, ct)
                ?? throw new IncidentDomainException(404, "SESSION_NOT_FOUND", "Parking session was not found at this site.");
            if (!string.IsNullOrWhiteSpace(session.NormalizedPlate))
                await guards.LockVehicleAsync(GateRules.NormalizePlate(session.NormalizedPlate), ct);
        }

        Guid? previousSlotId = session?.CurrentSlotId ?? reservation?.ActiveClaimSlotId ?? reservation?.TargetSlotId;
        var previousState = $"PHYSICAL:{targetSlot.PhysicalState};RESERVATION:{targetSlot.ReservationState}";
        var resultingEffect = normalizedCondition switch
        {
            SlotOverrideCondition.UnknownSlotRecovery =>
                $"VERIFIED_PHYSICAL:{(string.IsNullOrWhiteSpace(req.TargetPhysicalVerifiedState) ? "AVAILABLE" : req.TargetPhysicalVerifiedState.Trim().ToUpperInvariant())}",
            _ => $"OVERRIDE_TARGET_SLOT:{targetSlot.SlotCode}"
        };

        if (reservation is not null)
        {
            var existingAllocations = await lookup.ListAllocationsForReservationAsync(scope.TenantId, command.SiteId, reservation.Id, ct);
            foreach (var row in existingAllocations.Where(a => a.AllocationStatus == "RESERVED"))
                row.Release(now);

            reservation.ReassignClaimSlot(req.SlotId);
            await allocations.AddAsync(new SlotAllocationRow
            {
                Id = Guid.NewGuid(),
                ReservationId = reservation.Id,
                ParkingSessionId = session?.Id,
                TenantId = scope.TenantId,
                SiteId = command.SiteId,
                SlotId = req.SlotId,
                AllocatedStartTime = reservation.ExpectedStartTime,
                AllocatedEndTime = reservation.ClaimEndTime ?? reservation.ExpectedEndTime,
                AllocationStatus = session is not null ? "OCCUPIED" : "RESERVED",
                CreatedAt = now
            }, ct);
            resultingEffect = $"REASSIGNED_RESERVATION_CLAIM_TO:{targetSlot.SlotCode}";
        }

        if (session is not null)
        {
            session.RecordSlotScan(req.SlotId, now);
            resultingEffect = $"REASSIGNED_SESSION_SLOT_TO:{targetSlot.SlotCode}";
        }

        var auditRecord = SlotOverrideAudit.Record(
            scope.TenantId,
            command.SiteId,
            req.SlotId,
            previousSlotId,
            scope.UserId,
            normalizedCondition,
            req.Reason,
            previousState,
            resultingEffect,
            req.IncidentId,
            req.ReservationId,
            req.SessionId,
            normalizedKey,
            now);

        await overrides.AddAsync(auditRecord, ct);
        await auditPublisher.PublishAsync(new OperationsGateAuditV1(
            Guid.NewGuid(),
            now,
            scope.UserId,
            scope.TenantId,
            command.SiteId,
            $"MANUAL_SLOT_OVERRIDE_{normalizedCondition}",
            req.ReservationId,
            req.SessionId ?? auditRecord.Id), ct);

        await work.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        logger.LogInformation(
            "Audited manual slot override {OverrideId} ({Condition}) applied on slot {SlotId} at site {SiteId} by operator {OperatorUserId}.",
            auditRecord.Id, auditRecord.ApprovedCondition, req.SlotId, command.SiteId, scope.UserId);

        return IncidentProjectionMapper.ToDto(auditRecord);
    }
}
