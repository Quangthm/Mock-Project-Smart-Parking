using MediatR;

namespace UserService.Application.Usecase.IdentityAccess;

public sealed record OwnerScopeQuery(Guid Actor) : IRequest<OwnerScope>;