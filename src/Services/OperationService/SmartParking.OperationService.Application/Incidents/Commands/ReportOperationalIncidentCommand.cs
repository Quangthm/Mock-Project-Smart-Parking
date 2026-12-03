using MediatR;
using SmartParking.OperationService.Application.Incidents.DTOs;

namespace SmartParking.OperationService.Application.Incidents.Commands;

public sealed record ReportOperationalIncidentCommand(
    Guid SiteId,
    string? IdempotencyKey,
    ReportOperationalIncidentRequest Request) : IRequest<OperationalIncidentDto>;
