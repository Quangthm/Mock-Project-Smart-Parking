using MediatR;
using SmartParking.OperationService.Application.Incidents.DTOs;

namespace SmartParking.OperationService.Application.Incidents.Queries;

public sealed record ListOperationalIncidentsQuery(
    Guid SiteId,
    string? Status = null,
    string? IncidentType = null,
    bool? HasEvidence = null) : IRequest<IReadOnlyList<OperationalIncidentDto>>;
