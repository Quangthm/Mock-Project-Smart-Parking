using MediatR;
using UserService.Application.Common.Interfaces.Persistence;
using UserService.Application.Common.Models.Exceptions;

namespace UserService.Application.Usecase.IdentityAccess;

public sealed class OwnerScopeHandler(IIdentityAccessRepository repository) : IRequestHandler<OwnerScopeQuery, OwnerScope>
{
    public async Task<OwnerScope> Handle(OwnerScopeQuery request, CancellationToken cancellationToken)
    {
        var tenants = await repository.OwnerTenantsAsync(request.Actor, cancellationToken);
        if (tenants.Length == 0) throw new AuthException("FORBIDDEN", "Current Owner access is required.", 403);
        return new(request.Actor, tenants);
    }
}