using Microsoft.EntityFrameworkCore;
using UserService.Application.Common.Interfaces.Persistence;
using SmartParking.UserService.Domain.Entities;
using UserService.Persistence.Repositories.BaseRepository;

namespace UserService.Persistence.Repositories;

public class UserRepository
    : GenericRepository<User>,
      IUserRepository
{
    public UserRepository(AppDbContext dbContext)
        : base(dbContext)
    {
    }

    public async Task<User?> GetByIdForUpdateAsync(Guid userId, CancellationToken cancellationToken)
    {
        var tracked = dbContext.ChangeTracker.Entries<User>().SingleOrDefault(e => e.Entity.Id == userId);
        if (tracked is not null)
        {
            if (tracked.State != EntityState.Unchanged)
                throw new InvalidOperationException("The profile target already has pending mutations.");
            await tracked.ReloadAsync(cancellationToken);
            return tracked.State == EntityState.Detached || tracked.Entity.DeletedOn != null ? null : tracked.Entity;
        }
        return await dbSet.SingleOrDefaultAsync(u => u.Id == userId && u.DeletedOn == null, cancellationToken);
    }

    public async Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken)
    {
        return await this.dbSet
            .Include(u => u.Accounts)
            .ThenInclude(a => a.Role)
            .FirstOrDefaultAsync(user => user.Email == email && user.DeletedOn == null, cancellationToken);
    }

    public async Task<User?> GetByEmailForLoginAsync(string email, CancellationToken cancellationToken)
    {
        // The caller holds a transaction; row locking serializes failures across API instances.
        // Lock the users row first, then materialize fresh accounts only after that lock is held.
        var user = await this.dbSet
            .FromSqlInterpolated($"SELECT * FROM users WHERE (lower(email) = lower({email}) OR phone = {email}) AND deleted_at IS NULL FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);
        if (user is null) return null;

        // Discard any pre-lock values tracked earlier in this context before reading accounts.
        await this.dbContext.Entry(user).ReloadAsync(cancellationToken);

        // Keep the users -> accounts lock order shared with Administrator mutations.
        await this.dbContext.Accounts
            .FromSqlInterpolated($"SELECT * FROM accounts WHERE user_id = {user.Id} ORDER BY id FOR SHARE")
            .LoadAsync(cancellationToken);

        // A previously tracked Account is not refreshed by FromSql; reload so admin restrictions are current.
        foreach (var entry in this.dbContext.ChangeTracker.Entries<Account>()
                     .Where(e => e.Entity.UserId == user.Id).ToList())
            await entry.ReloadAsync(cancellationToken);

        await this.dbContext.Entry(user).Collection(u => u.Accounts).LoadAsync(cancellationToken);
        return user;
    }

    public async Task<User?> LockUserAndAccountsForRefreshAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (dbContext.Database.ProviderName != "Npgsql.EntityFrameworkCore.PostgreSQL")
            return await GetByIdWithRolesAsync(userId, cancellationToken);
        if (dbContext.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Refresh locks require the use case transaction.");
        await dbContext.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '5s'", cancellationToken);

        // Lock only the users row; accounts are read after the user lock in the shared lock order.
        var user = await dbSet
            .FromSqlInterpolated($"SELECT * FROM users WHERE id = {userId} AND deleted_at IS NULL FOR SHARE")
            .SingleOrDefaultAsync(cancellationToken);
        if (user is null) return null;

        await dbContext.Entry(user).ReloadAsync(cancellationToken);
        await dbContext.Accounts
            .FromSqlInterpolated($"SELECT * FROM accounts WHERE user_id = {userId} ORDER BY id FOR SHARE")
            .LoadAsync(cancellationToken);
        foreach (var entry in dbContext.ChangeTracker.Entries<Account>()
                     .Where(e => e.Entity.UserId == userId).ToList())
            await entry.ReloadAsync(cancellationToken);

        await dbContext.Entry(user).Collection(u => u.Accounts).LoadAsync(cancellationToken);
        return user;
    }

    public async Task<User?> GetByIdWithRolesAsync(Guid userId, CancellationToken cancellationToken)
    {
        return await this.dbSet
            .AsNoTracking()
            .Include(u => u.Accounts)
            .ThenInclude(a => a.Role)
            .FirstOrDefaultAsync(user => user.Id == userId, cancellationToken);
    }
}
