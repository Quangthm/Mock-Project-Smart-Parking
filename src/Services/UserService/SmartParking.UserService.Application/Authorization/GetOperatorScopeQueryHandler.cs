using MediatR;
using UserService.Application.Common.Interfaces.Services;

namespace UserService.Application.Authorization;

public sealed class GetOperatorScopeQueryHandler(IAccountAuthorizationService authorization)
    : IRequestHandler<GetOperatorScopeQuery, IdentityScope>
{
    public Task<IdentityScope> Handle(GetOperatorScopeQuery request, CancellationToken ct) =>
        authorization.OperatorScopeAsync(request.SiteId, ct);
}