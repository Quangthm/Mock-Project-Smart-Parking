using Microsoft.EntityFrameworkCore;
using UserService.Application.Common.Interfaces.Persistence;

namespace UserService.Persistence.Repositories;

public sealed class AccountIdentityReadRepository(AppDbContext db) : IAccountIdentityReadRepository
{
    public async Task<AccountIdentitySnapshot?> GetByAccountIdAsync(Guid accountId, CancellationToken ct)
    {
        return await (
            from account in db.Accounts.AsNoTracking()
            join user in db.Users.AsNoTracking() on account.UserId equals user.Id!.Value
            where account.Id == accountId
                  && account.DeletedOn == null
                  && user.DeletedOn == null
            select new AccountIdentitySnapshot(
                account.Id!.Value,
                user.Id!.Value,
                user.FullName,
                account.RoleCode,
                account.Status))
            .SingleOrDefaultAsync(ct);
    }
}
