using MediatR;
using SmartParking.OperationService.Application.Incidents.DTOs;

namespace SmartParking.OperationService.Application.Incidents.Queries;

public sealed record GetViolationFindingDetailQuery(Guid SiteId, Guid ViolationId)
    : IRequest<ViolationFindingDto>;
