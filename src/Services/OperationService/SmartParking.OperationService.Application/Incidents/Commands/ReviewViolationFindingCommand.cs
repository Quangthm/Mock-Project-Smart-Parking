using MediatR;
using SmartParking.OperationService.Application.Incidents.DTOs;

namespace SmartParking.OperationService.Application.Incidents.Commands;

public sealed record ReviewViolationFindingCommand(
    Guid SiteId,
    Guid ViolationId,
    string? IdempotencyKey,
    ReviewViolationFindingRequest Request) : IRequest<ViolationFindingDto>;
