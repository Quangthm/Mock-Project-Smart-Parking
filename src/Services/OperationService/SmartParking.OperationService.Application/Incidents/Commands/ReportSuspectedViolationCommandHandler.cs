using System.Text.Json;
using MediatR;
using Microsoft.Extensions.Logging;
using SmartParking.Contracts.Audit;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.Common.Interfaces.Services;
using SmartParking.OperationService.Application.Incidents.DTOs;
using SmartParking.OperationService.Domain.Entities;
using SmartParking.OperationService.Domain.Incidents;

namespace SmartParking.OperationService.Application.Incidents.Commands;

public sealed class ReportSuspectedViolationCommandHandler(
    IOperatorIdentityClient identity,
    IViolationFindingRepository findings,
    IOperationalIncidentRepository incidents,
    IConflictLookupRepository lookup,
    IOperationsConcurrency guards,
    IUnitOfWork work,
    IOperationsAuditPublisher audit,
    TimeProvider clock,
    ILogger<ReportSuspectedViolationCommandHandler> logger)
    : IRequestHandler<ReportSuspectedViolationCommand, ViolationFindingDto>
{
    public async Task<ViolationFindingDto> Handle(ReportSuspectedViolationCommand command, CancellationToken ct)
    {
        var scope = await identity.RequireSiteAsync(command.SiteId, ct);
        var req = command.Request;
        var normalizedKey = string.IsNullOrWhiteSpace(command.IdempotencyKey)
            ? null
            : command.IdempotencyKey.Trim();
        var normalizedCategory = req.ViolationCategory.Trim().ToUpperInvariant();

        if (normalizedKey is not null)
        {
            var existing = await findings.FindByIdempotencyKeyAsync(command.SiteId, normalizedKey, ct);
            if (existing is not null)
            {
                if (existing.TenantId != scope.TenantId ||
                    existing.ObservedSlotId != req.ObservedSlotId ||
                    existing.ViolationCategory != normalizedCategory ||
                    existing.ReservationId != req.ReservationId ||
                    existing.SessionId != req.SessionId)
                {
                    throw new IncidentDomainException(409, "IDEMPOTENCY_PAYLOAD_MISMATCH",
                        "Idempotency-Key was already used for a different violation payload.");
                }

                return IncidentProjectionMapper.ToDto(existing, isReplayed: true);
            }
        }

        if (req.IncidentId is { } incidentId &&
            await incidents.FindByIdAsync(scope.TenantId, command.SiteId, incidentId, ct) is null)
            throw new IncidentDomainException(404, "INCIDENT_NOT_FOUND", "Linked operational incident was not found at this site.");

        ParkingSessionRow? session = null;
        if (req.SessionId is { } sessionId)
        {
            session = await lookup.FindSessionByIdAsync(scope.TenantId, command.SiteId, sessionId, ct)
                ?? throw new IncidentDomainException(404, "SESSION_NOT_FOUND", "Parking session was not found at this site.");
        }

        var reservationId = req.ReservationId ?? session?.ReservationId;
        ReservationRow? reservation = null;
        IReadOnlyList<SlotAllocationRow> allocationHistory = [];

        if (reservationId is { } resId)
        {
            reservation = await lookup.FindReservationByIdAsync(scope.TenantId, command.SiteId, resId, ct)
                ?? throw new IncidentDomainException(404, "RESERVATION_NOT_FOUND", "Reservation was not found at this site.");

            allocationHistory = await lookup.ListAllocationsForReservationAsync(scope.TenantId, command.SiteId, resId, ct);
        }

        // BR-VIOL-02: An accepted alternate allocation (reallocation) is not a wrong-slot violation.
        var activeAllocation = allocationHistory
            .LastOrDefault(a => a.AllocationStatus is "RESERVED" or "OCCUPIED");

        var observedMatchesAcceptedReallocation =
            (activeAllocation is not null && activeAllocation.SlotId == req.ObservedSlotId) ||
            (reservation is not null && reservation.ActiveClaimSlotId == req.ObservedSlotId) ||
            (reservation is not null && reservation.ActiveClaimSlotId is null && reservation.TargetSlotId == req.ObservedSlotId);

        var snapshotJson = JsonSerializer.Serialize(allocationHistory.Select(a => new
        {
            a.Id,
            a.SlotId,
            a.ReservationId,
            a.ParkingSessionId,
            a.AllocationStatus,
            a.AllocatedStartTime,
            a.AllocatedEndTime,
            a.CreatedAt
        }));

        var now = clock.GetUtcNow();
        var finding = ViolationFinding.ReportSuspected(
            scope.TenantId,
            command.SiteId,
            scope.UserId,
            req.IncidentId,
            req.SessionId,
            reservationId,
            req.ObservedSlotId,
            req.ExpectedSlotId ?? reservation?.ActiveClaimSlotId ?? reservation?.TargetSlotId,
            activeAllocation?.Id,
            observedMatchesAcceptedReallocation,
            normalizedCategory,
            req.ObservationTime ?? now,
            now,
            req.EvidenceAvailable,
            req.LprConfidence,
            req.Notes,
            snapshotJson,
            normalizedKey);

        await using var transaction = await work.BeginTransactionAsync(ct);
        await guards.LockSiteAsync(command.SiteId, ct);

        await findings.AddAsync(finding, ct);
        await audit.PublishAsync(new OperationsGateAuditV1(
            Guid.NewGuid(),
            now,
            scope.UserId,
            scope.TenantId,
            command.SiteId,
            "VIOLATION_SUSPECTED_REPORTED",
            reservationId,
            req.SessionId ?? finding.Id), ct);

        await work.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        logger.LogInformation(
            "Suspected violation {ViolationId} ({Category}) recorded at site {SiteId} by operator {OperatorUserId}.",
            finding.Id, finding.ViolationCategory, command.SiteId, scope.UserId);

        return IncidentProjectionMapper.ToDto(finding);
    }
}
