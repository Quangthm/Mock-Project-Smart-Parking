using MediatR;
using Microsoft.Extensions.Logging;
using SmartParking.Contracts.Audit;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.Common.Interfaces.Services;
using SmartParking.OperationService.Application.Incidents.DTOs;
using SmartParking.OperationService.Domain.Incidents;

namespace SmartParking.OperationService.Application.Incidents.Commands;

public sealed class ReportOperationalIncidentCommandHandler(
    IOperatorIdentityClient identity,
    IOperationalIncidentRepository incidents,
    IConflictLookupRepository lookup,
    IOperationsConcurrency guards,
    IUnitOfWork work,
    IOperationsAuditPublisher audit,
    TimeProvider clock,
    ILogger<ReportOperationalIncidentCommandHandler> logger)
    : IRequestHandler<ReportOperationalIncidentCommand, OperationalIncidentDto>
{
    public async Task<OperationalIncidentDto> Handle(ReportOperationalIncidentCommand command, CancellationToken ct)
    {
        var scope = await identity.RequireSiteAsync(command.SiteId, ct);
        var normalizedKey = string.IsNullOrWhiteSpace(command.IdempotencyKey)
            ? null
            : command.IdempotencyKey.Trim();
        var req = command.Request;
        var normalizedType = req.IncidentType.Trim().ToUpperInvariant();

        if (normalizedKey is not null)
        {
            var existing = await incidents.FindByIdempotencyKeyAsync(command.SiteId, normalizedKey, ct);
            if (existing is not null)
            {
                if (existing.TenantId != scope.TenantId ||
                    existing.IncidentType != normalizedType ||
                    existing.SlotId != req.SlotId ||
                    existing.SessionId != req.SessionId ||
                    existing.ReservationId != req.ReservationId ||
                    !string.Equals(existing.Description, req.Description.Trim(), StringComparison.Ordinal))
                {
                    throw new IncidentDomainException(409, "IDEMPOTENCY_PAYLOAD_MISMATCH",
                        "Idempotency-Key was already used for a different incident payload.");
                }

                var existingHistory = await incidents.ListHistoryAsync(existing.Id, ct);
                return IncidentProjectionMapper.ToDto(existing, existingHistory, isReplayed: true);
            }
        }

        if (req.SessionId is { } sessionId)
        {
            var session = await lookup.FindSessionByIdAsync(scope.TenantId, command.SiteId, sessionId, ct);
            if (session is null)
                throw new IncidentDomainException(404, "SESSION_NOT_FOUND", "Parking session was not found at this site.");
        }

        if (req.ReservationId is { } reservationId)
        {
            var reservation = await lookup.FindReservationByIdAsync(scope.TenantId, command.SiteId, reservationId, ct);
            if (reservation is null)
                throw new IncidentDomainException(404, "RESERVATION_NOT_FOUND", "Reservation was not found at this site.");
        }

        var receiptTime = req.ReceiptTime ?? clock.GetUtcNow();
        var observationTime = req.ObservationTime ?? receiptTime;

        var (incident, history) = OperationalIncident.Report(
            scope.TenantId,
            command.SiteId,
            scope.UserId,
            normalizedType,
            req.SlotId,
            req.DeviceId,
            req.SessionId,
            req.ReservationId,
            req.ReferenceId,
            observationTime,
            receiptTime,
            req.EvidenceAvailable,
            req.EvidenceUrl,
            req.IsOfflineOutageReport,
            req.AssignedTo,
            req.AppealId,
            req.Description,
            normalizedKey);

        await using var transaction = await work.BeginTransactionAsync(ct);
        await guards.LockSiteAsync(command.SiteId, ct);

        await incidents.AddAsync(incident, history, ct);
        await audit.PublishAsync(new OperationsGateAuditV1(
            Guid.NewGuid(),
            receiptTime,
            scope.UserId,
            scope.TenantId,
            command.SiteId,
            req.IsOfflineOutageReport ? "INCIDENT_REPORTED_OFFLINE_OUTAGE" : "INCIDENT_REPORTED",
            req.ReservationId,
            req.SessionId ?? incident.Id), ct);

        await work.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        logger.LogInformation(
            "Operational incident {IncidentId} ({IncidentType}) reported at site {SiteId} by operator {OperatorUserId}; offlineOutage={OfflineOutage}.",
            incident.Id, incident.IncidentType, command.SiteId, scope.UserId, req.IsOfflineOutageReport);

        return IncidentProjectionMapper.ToDto(incident, [history]);
    }
}
