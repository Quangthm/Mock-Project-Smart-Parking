using MediatR;
using SmartParking.OperationService.Application.Incidents.DTOs;

namespace SmartParking.OperationService.Application.Incidents.Queries;

public sealed record ListReservationConflictsQuery(Guid SiteId)
    : IRequest<IReadOnlyList<ReservationConflictDto>>;
