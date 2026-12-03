using MediatR;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.Common.Interfaces.Services;
using SmartParking.OperationService.Application.Common.Models.Exceptions;
using SmartParking.OperationService.Domain.Entities;

namespace SmartParking.OperationService.Application.Usecase.Fines;

public sealed class IssueSessionFineCommandHandler(
    ISiteAppealAuthorizer authorizer,
    IParkingSessionRepository sessions,
    ISessionFineRepository fines,
    IUnitOfWork work,
    TimeProvider clock) : IRequestHandler<IssueSessionFineCommand, SessionFineDto>
{
    public async Task<SessionFineDto> Handle(IssueSessionFineCommand command, CancellationToken ct)
    {
        var scope = await authorizer.RequireSiteOperatorOrOwnerAsync(command.SiteId, ct);
        var session = await sessions.FindForUpdateAsync(scope.TenantId, command.SiteId, command.SessionId, ct)
            ?? throw new ReservationGateException(404, "PARKING_SESSION_NOT_FOUND", "Parking session was not found.");

        if (session.ExitTime is not null || session.SessionStatus == "COMPLETED")
            throw new ReservationGateException(409, "SESSION_ALREADY_COMPLETED", "Cannot issue a new fine on an already completed session.");

        var now = clock.GetUtcNow();
        var fine = SessionFine.Issue(
            Guid.NewGuid(),
            scope.TenantId,
            command.SiteId,
            session.Id,
            session.AccountId,
            command.Request.FineCode,
            command.Request.Reason,
            command.Request.Amount,
            scope.UserId,
            now);

        await fines.AddAsync(fine, ct);
        await work.SaveChangesAsync(ct);

        return new SessionFineDto(
            fine.Id,
            fine.SessionId,
            fine.SiteId,
            fine.AccountId,
            fine.FineCode,
            fine.Reason,
            fine.OriginalAmount,
            fine.AdjustedAmount,
            fine.Status,
            fine.IssuedBy,
            fine.IssuedAt);
    }
}
