using MediatR;
using UserService.Application.DTOs;

namespace UserService.Application.Usecase.IdentityAccess;

public sealed record ListOperatorsQuery(Guid Actor) : IRequest<IReadOnlyList<OperatorDto>>;