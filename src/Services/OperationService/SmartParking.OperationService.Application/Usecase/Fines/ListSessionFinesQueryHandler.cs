using MediatR;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.Common.Interfaces.Services;
using SmartParking.OperationService.Application.Common.Models.Exceptions;

namespace SmartParking.OperationService.Application.Usecase.Fines;

public sealed class ListSessionFinesQueryHandler(
    ISiteAppealAuthorizer authorizer,
    IParkingSessionRepository sessions,
    ISessionFineRepository fines) : IRequestHandler<ListSessionFinesQuery, IReadOnlyList<SessionFineDto>>
{
    public async Task<IReadOnlyList<SessionFineDto>> Handle(ListSessionFinesQuery query, CancellationToken ct)
    {
        var scope = await authorizer.RequireSessionFineReaderAsync(query.SiteId, query.SessionId, ct);
        var session = await sessions.FindForUpdateAsync(scope.TenantId, query.SiteId, query.SessionId, ct)
            ?? throw new ReservationGateException(404, "PARKING_SESSION_NOT_FOUND", "Parking session was not found.");

        var rows = await fines.ListBySessionAsync(session.Id, ct);
        if (rows.Any(f => f.TenantId != scope.TenantId || f.SiteId != query.SiteId || f.SessionId != session.Id))
            throw new ReservationGateException(409, "FINE_SCOPE_CONFLICT", "A fine's attribution conflicts with the parking session.");
        return rows.Select(f => new SessionFineDto(
            f.Id, f.SessionId, f.SiteId, f.AccountId, f.FineCode, f.Reason,
            f.OriginalAmount, f.AdjustedAmount, f.Status, f.IssuedBy, f.IssuedAt)).ToArray();
    }
}
