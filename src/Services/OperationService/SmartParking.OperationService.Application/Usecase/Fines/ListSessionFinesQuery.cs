using MediatR;

namespace SmartParking.OperationService.Application.Usecase.Fines;

public sealed record ListSessionFinesQuery(Guid SiteId, Guid SessionId) : IRequest<IReadOnlyList<SessionFineDto>>;
