using MediatR;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.Common.Interfaces.Services;
using SmartParking.OperationService.Application.Common.Models.Exceptions;
using SmartParking.OperationService.Domain;

namespace SmartParking.OperationService.Application.Usecase.ReservationGate;

public sealed class FindActiveParkingSessionByPlateQueryHandler(
    IOperatorIdentityClient identity,
    IParkingSessionRepository sessions) : IRequestHandler<FindActiveParkingSessionByPlateQuery, Guid>
{
    public async Task<Guid> Handle(FindActiveParkingSessionByPlateQuery request, CancellationToken ct)
    {
        var scope = await identity.RequireSiteAsync(request.SiteId, ct);
        var matches = await sessions.FindActiveByPlateAsync(
            scope.TenantId, request.SiteId, GateRules.NormalizePlate(request.Plate), ct);

        if (matches.Count == 0)
            throw new ReservationGateException(404, "PARKING_SESSION_NOT_FOUND",
                "No active parking session was found for this plate.");
        if (matches.Count > 1)
            throw new ReservationGateException(409, "AMBIGUOUS_ACTIVE_PARKING_SESSION",
                "More than one active parking session matches this plate.");

        var session = matches[0];
        if (session.LocationScannedAt is not null || session.CurrentSlotId is not null)
            throw new ReservationGateException(409, "PARKING_SESSION_ALREADY_LOCATED",
                "This active parking session is already assigned to a slot.");

        return session.Id;
    }
}
