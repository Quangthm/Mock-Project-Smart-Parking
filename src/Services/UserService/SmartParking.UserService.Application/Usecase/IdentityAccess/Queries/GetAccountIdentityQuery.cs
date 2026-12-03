using MediatR;

namespace UserService.Application.Usecase.IdentityAccess.Queries;

public sealed record GetAccountIdentityQuery(Guid AccountId) : IRequest<AccountIdentityDto?>;
