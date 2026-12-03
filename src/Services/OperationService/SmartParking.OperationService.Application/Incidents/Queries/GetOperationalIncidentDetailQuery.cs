using MediatR;
using SmartParking.OperationService.Application.Incidents.DTOs;

namespace SmartParking.OperationService.Application.Incidents.Queries;

public sealed record GetOperationalIncidentDetailQuery(Guid SiteId, Guid IncidentId)
    : IRequest<OperationalIncidentDto>;
