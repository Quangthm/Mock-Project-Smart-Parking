using MediatR;

namespace SmartParking.OperationService.Application.Usecase.Fines;

public sealed record IssueSessionFineCommand(
    Guid SiteId,
    Guid SessionId,
    IssueSessionFineRequest Request) : IRequest<SessionFineDto>;
