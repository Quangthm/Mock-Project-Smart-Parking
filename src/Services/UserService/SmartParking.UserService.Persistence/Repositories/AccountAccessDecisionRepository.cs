using Microsoft.EntityFrameworkCore;
using SmartParking.UserService.Domain.Entities;
using UserService.Application.Authorization;

namespace UserService.Persistence.Repositories;

public sealed class AccountAccessDecisionRepository(AppDbContext db) : IAccountAccessDecisionRepository
{
    public async Task LockWorkflowAsync(Guid workflowId, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null) throw new InvalidOperationException("Decision replay requires a UoW transaction.");
        var resource = $"account-current-workflow:{workflowId:D}";
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({resource}, 0))", ct);
    }
    public Task<AccountAccessDecision?> FindAsync(Guid workflowId, CancellationToken ct) =>
        db.Set<AccountAccessDecision>().AsNoTracking().SingleOrDefaultAsync(x => x.WorkflowId == workflowId, ct);
    public void Add(AccountAccessDecision decision) => db.Set<AccountAccessDecision>().Add(decision);
}