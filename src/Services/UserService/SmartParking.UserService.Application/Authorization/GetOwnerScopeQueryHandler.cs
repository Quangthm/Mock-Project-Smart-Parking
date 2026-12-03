using MediatR;
using UserService.Application.Common.Interfaces.Services;

namespace UserService.Application.Authorization;

public sealed class GetOwnerScopeQueryHandler(IAccountAuthorizationService authorization)
    : IRequestHandler<GetOwnerScopeQuery, IdentityScope>
{
    public Task<IdentityScope> Handle(GetOwnerScopeQuery request, CancellationToken ct) =>
        authorization.OwnerScopeAsync(ct);
}