using MediatR;
using Microsoft.Extensions.Logging;
using SmartParking.Contracts.Audit;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.Common.Interfaces.Services;
using SmartParking.OperationService.Application.Incidents.DTOs;
using SmartParking.OperationService.Application.Reservations;
using SmartParking.OperationService.Domain;
using SmartParking.OperationService.Domain.Entities;
using SmartParking.OperationService.Domain.Incidents;
using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.OperationService.Application.Incidents.Commands;

public sealed class RecoverReservationConflictCommandHandler(
    IOperatorIdentityClient identity,
    ISiteSlotStatusReader slotReader,
    IOperationalIncidentRepository incidents,
    IConflictRecoveryRepository recoveries,
    IConflictLookupRepository lookup,
    ISlotAllocationRepository allocations,
    IReservationAvailabilityRepository availability,
    IOperationsConcurrency guards,
    IUnitOfWork work,
    IOperationsAuditPublisher auditPublisher,
    TimeProvider clock,
    ILogger<RecoverReservationConflictCommandHandler> logger)
    : IRequestHandler<RecoverReservationConflictCommand, ConflictRecoveryRecordDto>
{
    public async Task<ConflictRecoveryRecordDto> Handle(RecoverReservationConflictCommand command, CancellationToken ct)
    {
        var scope = await identity.RequireSiteAsync(command.SiteId, ct);
        var req = command.Request;
        var normalizedAction = req.Action.Trim().ToUpperInvariant();
        var normalizedKey = string.IsNullOrWhiteSpace(command.IdempotencyKey)
            ? null
            : command.IdempotencyKey.Trim();

        if (normalizedKey is not null)
        {
            var existing = await recoveries.FindByIdempotencyKeyAsync(command.SiteId, normalizedKey, ct);
            if (existing is not null)
            {
                if (existing.TenantId != scope.TenantId ||
                    existing.ReservationId != command.ReservationId ||
                    existing.RecoveryAction != normalizedAction ||
                    existing.CandidateSlotId != req.CandidateSlotId)
                {
                    throw new IncidentDomainException(409, "IDEMPOTENCY_PAYLOAD_MISMATCH",
                        "Idempotency-Key was already used for a different conflict recovery payload.");
                }

                var currentBooking = await lookup.FindReservationByIdAsync(scope.TenantId, command.SiteId, command.ReservationId, ct);
                return IncidentProjectionMapper.ToDto(existing, currentBooking?.Status ?? "UNKNOWN", isReplayed: true);
            }
        }

        if (req.IncidentId is { } incidentId &&
            await incidents.FindByIdAsync(scope.TenantId, command.SiteId, incidentId, ct) is null)
            throw new IncidentDomainException(404, "INCIDENT_NOT_FOUND", "Linked operational incident was not found at this site.");

        var now = clock.GetUtcNow();
        await using var transaction = await work.BeginTransactionAsync(ct);
        await guards.LockSiteAsync(command.SiteId, ct);

        var reservation = await lookup.FindReservationByIdAsync(scope.TenantId, command.SiteId, command.ReservationId, ct)
            ?? throw new IncidentDomainException(404, "RESERVATION_NOT_FOUND", "Reservation was not found at this site.");

        if (req.ExpectedVersion.HasValue && req.ExpectedVersion.Value != reservation.Version)
            throw new IncidentDomainException(409, "RESOURCE_VERSION_CONFLICT", "The reservation changed; reload and retry.");

        if (!string.IsNullOrWhiteSpace(reservation.NormalizedPlate))
            await guards.LockVehicleAsync(GateRules.NormalizePlate(reservation.NormalizedPlate), ct);

        var originalSlotId = reservation.ActiveClaimSlotId ?? reservation.TargetSlotId;
        var priorRevision = reservation.Version;
        Guid? resultingAllocationId = null;

        if (normalizedAction == ConflictRecoveryAction.AssignAlternative)
        {
            var candidateSlotId = req.CandidateSlotId!.Value;
            var slots = await slotReader.ReadSiteSlotsAsync(command.SiteId, ct);
            var candidate = slots.SingleOrDefault(s => s.SlotId == candidateSlotId)
                ?? throw new IncidentDomainException(404, "SLOT_NOT_FOUND", "Candidate slot was not found at this site.");

            if (candidate.PhysicalState == "UNKNOWN")
                throw new IncidentDomainException(409, "UNKNOWN_SLOT_EXCLUDED",
                    "Candidate slot has UNKNOWN physical state and cannot be allocated.");

            if (candidate.PhysicalState == "OCCUPIED")
                throw new IncidentDomainException(409, "OCCUPIED_SLOT_NON_DISPLACEMENT",
                    "Cannot displace an already occupied slot during conflict recovery.");

            if (candidate.PhysicalState != "AVAILABLE")
                throw new IncidentDomainException(409, "SLOT_UNAVAILABLE",
                    $"Candidate slot is not available (state={candidate.PhysicalState}).");

            if (!string.Equals(candidate.SupportedVehicleType, reservation.VehicleType, StringComparison.OrdinalIgnoreCase))
                throw new IncidentDomainException(422, "INCOMPATIBLE_VEHICLE_CATEGORY",
                    "Candidate slot does not support the reservation vehicle category.");

            var activeSessions = await lookup.ListActiveSiteSessionsAsync(scope.TenantId, command.SiteId, ct);
            if (activeSessions.Any(s => s.CurrentSlotId == candidateSlotId))
                throw new IncidentDomainException(409, "OCCUPIED_SLOT_NON_DISPLACEMENT",
                    "Cannot displace an active parking session occupying the candidate slot.");

            var siteReservations = await lookup.ListSiteReservationsAsync(scope.TenantId, command.SiteId, ct);
            var endWindow = reservation.ClaimEndTime ?? reservation.ExpectedEndTime;
            var claims = siteReservations
                .Where(r => r.Id != reservation.Id && (r.ActiveClaimSlotId ?? r.TargetSlotId).HasValue)
                .Select(r => new CapacityDemand(
                    r.Id,
                    r.ActiveClaimSlotId ?? r.TargetSlotId,
                    r.ExpectedStartTime,
                    r.ClaimEndTime ?? r.ExpectedEndTime,
                    CountsQuota: true,
                    Category: r.VehicleType,
                    Allocations: null,
                    TargetSlot: r.TargetSlotId,
                    Status: r.Status,
                    AcceptedProtection: null,
                    HoldExpiresAt: r.HoldExpiresAt,
                    CreatedAt: r.CreatedAt))
                .ToArray();
            var visits = activeSessions
                .Select(s => new CapacityVisit(s.Id, s.ReservationId, s.CurrentSlotId, s.EntryTime, s.VehicleType))
                .ToArray();
            var proposed = new CapacityDemand(
                reservation.Id,
                candidateSlotId,
                reservation.ExpectedStartTime,
                endWindow,
                CountsQuota: true,
                Category: reservation.VehicleType,
                Allocations: null,
                TargetSlot: candidateSlotId,
                Status: reservation.Status,
                AcceptedProtection: null,
                HoldExpiresAt: reservation.HoldExpiresAt,
                CreatedAt: reservation.CreatedAt);

            var decision = ReservationAvailability.Evaluate(proposed, claims, visits, null, now, TimeSpan.FromHours(4), null, ct);
            if (!decision.Allowed)
                throw new IncidentDomainException(409, decision.Rejection ?? "CONFLICT_ALTERNATIVE_UNAVAILABLE",
                    "Candidate slot overlaps an existing commitment or occupation.");

            var existingAllocations = await lookup.ListAllocationsForReservationAsync(scope.TenantId, command.SiteId, reservation.Id, ct);
            foreach (var row in existingAllocations.Where(a => a.AllocationStatus == "RESERVED"))
                row.Release(now);

            reservation.ReassignClaimSlot(candidateSlotId);
            var newAllocation = new SlotAllocationRow
            {
                Id = Guid.NewGuid(),
                ReservationId = reservation.Id,
                ParkingSessionId = null,
                TenantId = scope.TenantId,
                SiteId = command.SiteId,
                SlotId = candidateSlotId,
                AllocatedStartTime = reservation.ExpectedStartTime,
                AllocatedEndTime = endWindow,
                AllocationStatus = "RESERVED",
                CreatedAt = now
            };
            await allocations.AddAsync(newAllocation, ct);
            resultingAllocationId = newAllocation.Id;
        }
        else if (normalizedAction == ConflictRecoveryAction.EscalateFacilityFailure)
        {
            if (reservation.AccountId != Guid.Empty)
                await availability.LockAccountAsync(reservation.AccountId, ct);

            var existingAllocations = await lookup.ListAllocationsForReservationAsync(scope.TenantId, command.SiteId, reservation.Id, ct);
            foreach (var row in existingAllocations.Where(a => a.AllocationStatus == "RESERVED"))
                row.Release(now);

            reservation.CancelForFacilityFailure();
            if (reservation.AccountId != Guid.Empty)
            {
                var evidence = ReservationCancellationEvidence.Record(
                    Guid.NewGuid(),
                    reservation.Id,
                    reservation.AccountId,
                    now,
                    "FACILITY_FAILURE",
                    null,
                    string.IsNullOrWhiteSpace(reservation.AcceptedOperationalPolicySnapshot)
                        ? "{}"
                        : reservation.AcceptedOperationalPolicySnapshot);
                await lookup.AddCancellationEvidenceAsync(evidence, ct);
            }
        }

        var record = ConflictRecoveryRecord.Create(
            scope.TenantId,
            command.SiteId,
            reservation.Id,
            req.IncidentId,
            originalSlotId,
            req.CandidateSlotId,
            normalizedAction,
            scope.UserId,
            req.Reason,
            priorRevision,
            resultingAllocationId,
            normalizedKey,
            now);

        await recoveries.AddAsync(record, ct);
        await auditPublisher.PublishAsync(new OperationsGateAuditV1(
            Guid.NewGuid(),
            now,
            scope.UserId,
            scope.TenantId,
            command.SiteId,
            $"CONFLICT_RECOVERY_{normalizedAction}",
            reservation.Id,
            resultingAllocationId ?? record.Id), ct);

        await work.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        logger.LogInformation(
            "Conflict recovery {RecoveryId} ({Action}) executed for reservation {ReservationId} at site {SiteId} by operator {OperatorUserId}.",
            record.Id, record.RecoveryAction, reservation.Id, command.SiteId, scope.UserId);

        return IncidentProjectionMapper.ToDto(record, reservation.Status);
    }
}
