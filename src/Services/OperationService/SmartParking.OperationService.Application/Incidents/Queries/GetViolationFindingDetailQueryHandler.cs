using MediatR;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.Common.Interfaces.Services;
using SmartParking.OperationService.Application.Incidents.DTOs;
using SmartParking.OperationService.Domain.Incidents;

namespace SmartParking.OperationService.Application.Incidents.Queries;

public sealed class GetViolationFindingDetailQueryHandler(
    IOperatorIdentityClient identity,
    IViolationFindingRepository findings)
    : IRequestHandler<GetViolationFindingDetailQuery, ViolationFindingDto>
{
    public async Task<ViolationFindingDto> Handle(GetViolationFindingDetailQuery request, CancellationToken ct)
    {
        var scope = await identity.RequireSiteAsync(request.SiteId, ct);
        var finding = await findings.FindByIdAsync(scope.TenantId, request.SiteId, request.ViolationId, ct)
            ?? throw new IncidentDomainException(404, "VIOLATION_NOT_FOUND", "Violation finding was not found at this site.");
        return IncidentProjectionMapper.ToDto(finding);
    }
}
