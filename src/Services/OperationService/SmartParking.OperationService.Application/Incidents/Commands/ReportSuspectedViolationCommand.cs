using MediatR;
using SmartParking.OperationService.Application.Incidents.DTOs;

namespace SmartParking.OperationService.Application.Incidents.Commands;

public sealed record ReportSuspectedViolationCommand(
    Guid SiteId,
    string? IdempotencyKey,
    ReportSuspectedViolationRequest Request) : IRequest<ViolationFindingDto>;
