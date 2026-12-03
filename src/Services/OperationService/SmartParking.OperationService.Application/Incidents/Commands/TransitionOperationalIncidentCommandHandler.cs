using MediatR;
using Microsoft.Extensions.Logging;
using SmartParking.Contracts.Audit;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.Common.Interfaces.Services;
using SmartParking.OperationService.Application.Incidents.DTOs;
using SmartParking.OperationService.Domain.Incidents;

namespace SmartParking.OperationService.Application.Incidents.Commands;

public sealed class TransitionOperationalIncidentCommandHandler(
    IOperatorIdentityClient identity,
    IOperationalIncidentRepository incidents,
    IOperationsConcurrency guards,
    IUnitOfWork work,
    IOperationsAuditPublisher audit,
    TimeProvider clock,
    ILogger<TransitionOperationalIncidentCommandHandler> logger)
    : IRequestHandler<TransitionOperationalIncidentCommand, OperationalIncidentDto>
{
    public async Task<OperationalIncidentDto> Handle(TransitionOperationalIncidentCommand command, CancellationToken ct)
    {
        var scope = await identity.RequireSiteAsync(command.SiteId, ct);
        var req = command.Request;
        var now = clock.GetUtcNow();

        await using var transaction = await work.BeginTransactionAsync(ct);
        await guards.LockSiteAsync(command.SiteId, ct);

        var incident = await incidents.FindByIdAsync(scope.TenantId, command.SiteId, command.IncidentId, ct)
            ?? throw new IncidentDomainException(404, "INCIDENT_NOT_FOUND", "Operational incident was not found at this site.");

        var historyEntry = incident.Transition(
            req.TargetStatus,
            scope.UserId,
            req.ExpectedVersion,
            req.AssignedTo,
            req.Reason,
            req.EvidenceAvailable,
            req.EvidenceUrl,
            req.ResolutionNotes,
            req.AppealId,
            now);

        await incidents.AddHistoryAsync(historyEntry, ct);
        await audit.PublishAsync(new OperationsGateAuditV1(
            Guid.NewGuid(),
            now,
            scope.UserId,
            scope.TenantId,
            command.SiteId,
            historyEntry.Action,
            incident.ReservationId,
            incident.SessionId ?? incident.Id), ct);

        await work.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        logger.LogInformation(
            "Operational incident {IncidentId} transitioned to {Status} (version {Version}) at site {SiteId} by operator {OperatorUserId}.",
            incident.Id, incident.Status, incident.Version, command.SiteId, scope.UserId);

        var fullHistory = await incidents.ListHistoryAsync(incident.Id, ct);
        return IncidentProjectionMapper.ToDto(incident, fullHistory);
    }
}
