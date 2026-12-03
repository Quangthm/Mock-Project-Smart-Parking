using SmartParking.UserService.Domain.Entities;
using UserService.Application.Common.Interfaces.Persistence;
using UserService.Application.DTOs;

namespace SmartParking.UserService.Tests;

internal sealed class FakeIdentityWorkflowStore : IIdentityWorkflowStore
{
    public Dictionary<Guid, User> Users { get; } = [];
    public List<UserAccessAuditEvent> AuditEvents { get; } = [];
    public List<object> Staged { get; } = [];
    public int UserRevocations { get; private set; }
    public int AccountRevocations { get; private set; }
    public Guid? LastRevokedAccountId { get; private set; }
    public int Saves { get; private set; }
    public bool AdminActive { get; set; } = true;

    public Task<bool> IsActiveAdminAsync(Guid id, CancellationToken ct) => Task.FromResult(AdminActive);

    public Task<User?> LockTargetUserAndAccountsAsync(Guid userId, CancellationToken ct) =>
        Task.FromResult(Users.GetValueOrDefault(userId));

    public Task<UserAccessAuditEvent?> FindAuditEventByIdempotencyKeyAsync(Guid actorUserId,
        string idempotencyKey, CancellationToken ct) => Task.FromResult(AuditEvents
        .FirstOrDefault(e => e.ActorUserId == actorUserId && e.IdempotencyKey == idempotencyKey));

    public Task<int> RevokeActiveSessionsForUserAsync(Guid userId, CancellationToken ct)
    {
        UserRevocations++;
        return Task.FromResult(1);
    }

    public Task<int> RevokeActiveSessionsForAccountAsync(Guid userId, Guid accountId, CancellationToken ct)
    {
        AccountRevocations++;
        LastRevokedAccountId = accountId;
        return Task.FromResult(1);
    }

    public Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken ct) =>
        Task.FromResult<IUnitOfWorkTransaction>(new FakeWorkflowTransaction());

    public Task<int> SaveChangesAsync(CancellationToken ct)
    {
        Saves++;
        return Task.FromResult(1);
    }

    public void Stage<T>(T entity) where T : class
    {
        Staged.Add(entity);
        if (entity is UserAccessAuditEvent audit) AuditEvents.Add(audit);
    }

    public Task<(List<User> Items, int Total)> SearchUsersAsync(UserSearchDto query, CancellationToken ct)
    {
        var items = Users.Values.Where(u => u.DeletedOn is null).OrderBy(u => u.Id).ToList();
        return Task.FromResult((items.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToList(), items.Count));
    }

    public Task<User?> FindManagedUserAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Users.GetValueOrDefault(id));

    public Task<List<UserLoginActivity>> ReadLoginActivityAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(new List<UserLoginActivity>());

    public Task<int> CancelChallengeDeliveriesAsync(Guid previous, CancellationToken ct) => throw new NotSupportedException();
    public Task<User?> LockPendingOwnerByContactAsync(string contact, CancellationToken ct) => throw new NotSupportedException();
    public Task<OwnerApplication?> FindOwnerApplicationByUserAsync(Guid? userId, CancellationToken ct) => throw new NotSupportedException();
    public Task<AuthChallenge?> FindOwnerContactAsync(Guid? userId, CancellationToken ct) => throw new NotSupportedException();
    public Task<OwnerApplication?> FindOwnerApplicationByEmailAsync(string email, CancellationToken ct) => throw new NotSupportedException();
    public Task<AuthChallenge?> FindOwnerSetupRecoveryChallengeAsync(Guid userId, CancellationToken ct) => throw new NotSupportedException();
    public Task<bool> HasOwnerSetupAsync(Guid userId, CancellationToken ct) => throw new NotSupportedException();
    public Task<User?> LockLoginUserByContactAsync(string contact, CancellationToken ct) => throw new NotSupportedException();
    public Task<AuthChallenge?> FindOutstandingLoginAsync(Guid? userId, CancellationToken ct) => throw new NotSupportedException();
    public Task<Guid?> FindChallengeUserIdAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
    public Task<User> LockUserAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
    public Task<AuthChallenge?> LockChallengeAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
    public Task<int> CloseOwnerPhoneChallengesAsync(Guid userId, DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();
    public Task<int> CancelOwnerPhoneDeliveriesAsync(Guid userId, CancellationToken ct) => throw new NotSupportedException();
    public Task<User> LockUserWithRolesAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
    public Task<MfaCredential?> LockMfaCredentialAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
    public Task<WorkflowDelivery?> LockDeliveryAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
    public Task<Guid?[]> ReadInvitationTenantsAsync(Guid userId, CancellationToken ct) => throw new NotSupportedException();
    public Task<List<WorkflowDelivery>> LockDueDeliveryAsync(DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();
    public ValueTask<AuthChallenge?> FindChallengeAsync(Guid challengeId, CancellationToken ct) => throw new NotSupportedException();
    public Task<bool> IsMfaEnabledAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
    public Task<int> CountUnusedRecoveryCodesAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
    public Task<int> DeleteRecoveryCodesAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
    public Task<MfaRecoveryCode?> FindUnusedRecoveryCodeAsync(Guid userId, string hash, CancellationToken ct) => throw new NotSupportedException();
    public Task<int> CloseLoginChallengesAsync(Guid id, DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();
    public Task<int> RevokeMfaSessionsAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
    public Task<bool> ContactExistsAsync(string? email, string? phone, CancellationToken ct) => throw new NotSupportedException();
    public Task<User?> FindPendingDriverAsync(string contact, CancellationToken ct) => throw new NotSupportedException();
    public Task<DriverRegistration?> FindPendingDriverRegistrationAsync(Guid? userId, CancellationToken ct) => throw new NotSupportedException();
    public Task<DriverRegistration?> LockDriverRegistrationAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
    public Task<bool> OwnerContactExistsAsync(string email, string phone, CancellationToken ct) => throw new NotSupportedException();
    public Task<OwnerApplication?> LockOwnerApplicationAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
    public Task<AuthChallenge> GetOwnerContactAsync(Guid userId, CancellationToken ct) => throw new NotSupportedException();
    public Task<List<OwnerApplication>> ListOwnerApplicationsAsync(CancellationToken ct) => throw new NotSupportedException();
    public Task<Guid[]> ReadVerifiedUserIdsAsync(CancellationToken ct) => throw new NotSupportedException();
    public Task<WorkflowDelivery[]> ReadOwnerDecisionDeliveriesAsync(CancellationToken ct) => throw new NotSupportedException();
    public Task LockOwnerAccountsAsync(Guid userId, CancellationToken ct) => throw new NotSupportedException();
    public Task<bool> HasPendingOwnerAccountAsync(Guid userId, CancellationToken ct) => throw new NotSupportedException();
    public Task EnsureOwnerTenantAsync(Guid id, string name, string email, string phone, CancellationToken ct) => throw new NotSupportedException();
    public Task<User?> LockOptionalUserAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
    public Task<int> RevokeActiveSessionsAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
    public Task LoadUserRolesAsync(User user, CancellationToken ct) => throw new NotSupportedException();
    public Task<List<Guid>> LockActiveAdminAccountsAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
    public Task<Guid[]> ReadOwnerTenantsAsync(Guid actor, CancellationToken ct) => throw new NotSupportedException();
    public Guid PendingOtpRecipient(string destination) => throw new NotSupportedException();
    public Task<int> CancelDriverOtpDeliveriesAsync(Guid userId, CancellationToken ct) => throw new NotSupportedException();
    public Task CommitCurrentTransactionAsync(CancellationToken ct) => throw new NotSupportedException();
    public Task SaveRegistrationAsync(CancellationToken ct) => throw new NotSupportedException();
    public void RemoveCredential(MfaCredential credential) => throw new NotSupportedException();
    public bool IsNewCredential(MfaCredential credential) => throw new NotSupportedException();
    public void ResetTracking() => throw new NotSupportedException();
    public void ForgetRecoveryCodes() => throw new NotSupportedException();
}