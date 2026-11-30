using MediatR;
using UserService.Application.Common.Interfaces.Services;

namespace UserService.Application.Usecase.IdentityAccess;

public sealed record OperatorAssignmentsQuery(Guid Actor) : IRequest<IReadOnlyList<OperatorAssignment>>;