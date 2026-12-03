using MediatR;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.Common.Interfaces.Services;
using SmartParking.OperationService.Application.Incidents.DTOs;
using SmartParking.OperationService.Domain.Incidents;

namespace SmartParking.OperationService.Application.Incidents.Queries;

public sealed class GetOperationalIncidentDetailQueryHandler(
    IOperatorIdentityClient identity,
    IOperationalIncidentRepository incidents)
    : IRequestHandler<GetOperationalIncidentDetailQuery, OperationalIncidentDto>
{
    public async Task<OperationalIncidentDto> Handle(GetOperationalIncidentDetailQuery request, CancellationToken ct)
    {
        var scope = await identity.RequireSiteAsync(request.SiteId, ct);
        var incident = await incidents.FindByIdAsync(scope.TenantId, request.SiteId, request.IncidentId, ct)
            ?? throw new IncidentDomainException(404, "INCIDENT_NOT_FOUND", "Operational incident was not found at this site.");
        var history = await incidents.ListHistoryAsync(incident.Id, ct);
        return IncidentProjectionMapper.ToDto(incident, history);
    }
}
