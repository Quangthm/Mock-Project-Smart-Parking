using MediatR;
using Microsoft.Extensions.Logging;
using SmartParking.Contracts.Audit;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.Common.Interfaces.Services;
using SmartParking.OperationService.Application.Incidents.DTOs;
using SmartParking.OperationService.Domain.Incidents;

namespace SmartParking.OperationService.Application.Incidents.Commands;

public sealed class ReviewViolationFindingCommandHandler(
    IOperatorIdentityClient identity,
    IViolationFindingRepository findings,
    IOperationsConcurrency guards,
    IUnitOfWork work,
    IOperationsAuditPublisher audit,
    TimeProvider clock,
    ILogger<ReviewViolationFindingCommandHandler> logger)
    : IRequestHandler<ReviewViolationFindingCommand, ViolationFindingDto>
{
    public async Task<ViolationFindingDto> Handle(ReviewViolationFindingCommand command, CancellationToken ct)
    {
        var scope = await identity.RequireSiteAsync(command.SiteId, ct);
        var req = command.Request;
        var now = clock.GetUtcNow();

        await using var transaction = await work.BeginTransactionAsync(ct);
        await guards.LockSiteAsync(command.SiteId, ct);

        var finding = await findings.FindByIdAsync(scope.TenantId, command.SiteId, command.ViolationId, ct)
            ?? throw new IncidentDomainException(404, "VIOLATION_NOT_FOUND", "Violation finding was not found at this site.");

        finding.Review(
            req.TargetStatus,
            scope.UserId,
            req.ExpectedVersion,
            req.Reason,
            req.PermittedConsequence,
            req.PublishedObligationRef,
            req.EvidenceAvailable,
            now);

        await audit.PublishAsync(new OperationsGateAuditV1(
            Guid.NewGuid(),
            now,
            scope.UserId,
            scope.TenantId,
            command.SiteId,
            $"VIOLATION_{finding.Status}",
            finding.ReservationId,
            finding.SessionId ?? finding.Id), ct);

        await work.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        logger.LogInformation(
            "Violation finding {ViolationId} reviewed to {Status} (consequence={Consequence}) at site {SiteId} by operator {OperatorUserId}.",
            finding.Id, finding.Status, finding.PermittedConsequence, command.SiteId, scope.UserId);

        return IncidentProjectionMapper.ToDto(finding);
    }
}
