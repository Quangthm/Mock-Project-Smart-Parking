using MediatR;
using SmartParking.OperationService.Application.Incidents.DTOs;

namespace SmartParking.OperationService.Application.Incidents.Commands;

public sealed record TransitionOperationalIncidentCommand(
    Guid SiteId,
    Guid IncidentId,
    string? IdempotencyKey,
    TransitionOperationalIncidentRequest Request) : IRequest<OperationalIncidentDto>;
