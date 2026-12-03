using MediatR;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.Common.Interfaces.Services;
using SmartParking.OperationService.Application.Incidents.DTOs;
using SmartParking.OperationService.Domain.Incidents;

namespace SmartParking.OperationService.Application.Incidents.Queries;

public sealed class ListOperationalIncidentsQueryHandler(
    IOperatorIdentityClient identity,
    IOperationalIncidentRepository incidents)
    : IRequestHandler<ListOperationalIncidentsQuery, IReadOnlyList<OperationalIncidentDto>>
{
    public async Task<IReadOnlyList<OperationalIncidentDto>> Handle(
        ListOperationalIncidentsQuery request,
        CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(request.Status) &&
            !IncidentStatus.IsValid(request.Status.Trim().ToUpperInvariant()))
            throw new IncidentDomainException(400, "INVALID_INCIDENT_STATUS", "Status filter is invalid.");

        if (!string.IsNullOrWhiteSpace(request.IncidentType) &&
            !IncidentType.IsValid(request.IncidentType.Trim().ToUpperInvariant()))
            throw new IncidentDomainException(400, "INVALID_INCIDENT_TYPE", "Incident type filter is invalid.");

        var scope = await identity.RequireSiteAsync(request.SiteId, ct);
        var items = await incidents.ListBySiteAsync(
            scope.TenantId, request.SiteId, request.Status, request.IncidentType, request.HasEvidence, ct);

        return items.Select(i => IncidentProjectionMapper.ToDto(i, [])).ToArray();
    }
}
