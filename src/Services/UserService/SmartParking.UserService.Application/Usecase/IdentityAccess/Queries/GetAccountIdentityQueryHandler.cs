using MediatR;
using UserService.Application.Common.Interfaces.Persistence;

namespace UserService.Application.Usecase.IdentityAccess.Queries;

public sealed class GetAccountIdentityQueryHandler(IAccountIdentityReadRepository? repository = null)
    : IRequestHandler<GetAccountIdentityQuery, AccountIdentityDto?>
{
    public async Task<AccountIdentityDto?> Handle(GetAccountIdentityQuery request, CancellationToken ct)
    {
        if (repository is null || request.AccountId == Guid.Empty)
        {
            return null;
        }

        var snapshot = await repository.GetByAccountIdAsync(request.AccountId, ct);
        return snapshot is null
            ? null
            : new AccountIdentityDto(
                snapshot.AccountId,
                snapshot.UserId,
                snapshot.FullName,
                snapshot.RoleCode,
                snapshot.AccountStatus);
    }
}
