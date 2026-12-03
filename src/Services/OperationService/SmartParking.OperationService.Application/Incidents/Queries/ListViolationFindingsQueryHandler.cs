using MediatR;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.Common.Interfaces.Services;
using SmartParking.OperationService.Application.Incidents.DTOs;
using SmartParking.OperationService.Domain.Incidents;

namespace SmartParking.OperationService.Application.Incidents.Queries;

public sealed class ListViolationFindingsQueryHandler(
    IOperatorIdentityClient identity,
    IViolationFindingRepository findings)
    : IRequestHandler<ListViolationFindingsQuery, IReadOnlyList<ViolationFindingDto>>
{
    public async Task<IReadOnlyList<ViolationFindingDto>> Handle(ListViolationFindingsQuery request, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(request.Status) &&
            !ViolationStatus.IsValid(request.Status.Trim().ToUpperInvariant()))
            throw new IncidentDomainException(400, "INVALID_VIOLATION_STATUS", "Violation status filter is invalid.");

        var scope = await identity.RequireSiteAsync(request.SiteId, ct);
        var items = await findings.ListBySiteAsync(scope.TenantId, request.SiteId, request.Status, ct);
        return items.Select(f => IncidentProjectionMapper.ToDto(f)).ToArray();
    }
}
