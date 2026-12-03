using MediatR;
using SmartParking.OperationService.Application.Incidents.DTOs;

namespace SmartParking.OperationService.Application.Incidents.Queries;

public sealed record ListViolationFindingsQuery(Guid SiteId, string? Status = null)
    : IRequest<IReadOnlyList<ViolationFindingDto>>;
