using Microsoft.EntityFrameworkCore;
using SmartParking.UserService.Domain.Entities;
using SmartParking.UserService.Domain.Enum;
using UserService.Application.Authorization;

namespace UserService.Persistence.Repositories;

public sealed class AccountAuthorityRepository(AppDbContext db) : IAccountAuthorityRepository
{
    public Task<CurrentAccountAuthority?> ReadAsync(Guid userId, Guid accountId, DateTimeOffset now, CancellationToken ct) =>
        db.Accounts.AsNoTracking().Where(a => a.Id == accountId && a.UserId == userId)
            .Select(a => new CurrentAccountAuthority(
                a.User.DeletedOn == null && a.User.Status == UserStatus.Active
                    && a.User.AdminLockedAt == null && a.User.AdminDisabledAt == null
                    && (a.User.LockedUntil == null || a.User.LockedUntil <= now),
                a.DeletedOn == null && a.Status == "ACTIVE" && a.AdminDisabledAt == null,
                a.RoleCode == "DRIVER" && db.Roles.Any(r => r.Code == a.RoleCode)))
            .SingleOrDefaultAsync(ct);
}