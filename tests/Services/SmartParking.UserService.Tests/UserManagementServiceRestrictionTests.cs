using System.Diagnostics;
using SmartParking.UserService.Domain.Entities;
using SmartParking.UserService.Domain.Enum;
using UserService.Application.Common.Models.Exceptions;
using UserService.Application.DTOs;
using UserService.Application.Services;
using Xunit;

namespace SmartParking.UserService.Tests;

public sealed class UserManagementServiceRestrictionTests
{
    private static readonly Guid AdminId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid AdminAccountId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    private readonly TestClock clock = new();
    private readonly FakeIdentityWorkflowStore store = new();
    private readonly User target;
    private readonly Account targetAccount;
    private readonly UserManagementService service;

    public UserManagementServiceRestrictionTests()
    {
        var adminAccount = new Account
        {
            Id = AdminAccountId, UserId = AdminId, RoleCode = "ADMIN", Status = "ACTIVE"
        };
        var admin = new User
        {
            Id = AdminId, FullName = "Admin", Email = "admin@example.test", Status = UserStatus.Active,
            CreatedOn = clock.Now, Accounts = [adminAccount]
        };
        adminAccount.User = admin;
        adminAccount.UserId = AdminId;
        targetAccount = new Account
        {
            Id = Guid.NewGuid(), UserId = Guid.NewGuid(), RoleCode = "DRIVER", Status = "ACTIVE",
            CreatedOn = clock.Now
        };
        target = new User
        {
            Id = targetAccount.UserId, FullName = "Target Driver", Email = "target@example.test",
            Status = UserStatus.Active, CreatedOn = clock.Now, Accounts = [targetAccount]
        };
        targetAccount.User = target;
        store.Users[admin.Id!.Value] = admin;
        store.Users[target.Id!.Value] = target;
        service = new UserManagementService(store, clock,
            new FakeAccountAuthorizationService(admin, adminAccount),
            new StubCorrelationIdAccessor("trace-123"));
    }

    private static UserStatusActionRequest UserAction(string action, string reason = "policy",
        string? key = null) => new() { Action = action, Reason = reason, IdempotencyKey = key };

    private static AccountStatusActionRequest AccountAction(string action, string reason = "policy",
        string? key = null) => new() { Action = action, Reason = reason, IdempotencyKey = key };

    [Fact]
    public async Task DirectoryProjectsAccountsAndProtectedAdminState()
    {
        var page = await service.ListAsync(AdminId, new UserSearchDto(), default);

        var listedTarget = Assert.Single(page.Items, u => u.Id == target.Id);
        Assert.False(listedTarget.IsProtectedAdmin);
        var account = Assert.Single(listedTarget.Accounts);
        Assert.Equal(targetAccount.Id, account.Id);
        Assert.Equal("driver", account.Role);
        Assert.Equal("DRIVER", account.RoleCode);
        Assert.Equal("active", account.Status);
        Assert.Equal("active", listedTarget.Status);

        var listedAdmin = Assert.Single(page.Items, u => u.Id == AdminId);
        Assert.True(listedAdmin.IsProtectedAdmin);
    }

    [Fact]
    public async Task AllSixActionsRequireANonBlankReason()
    {
        foreach (var action in new[] { "LOCK_USER", "UNLOCK_USER", "DISABLE_USER", "RE_ENABLE_USER" })
        {
            var blank = await Assert.ThrowsAsync<AuthException>(() =>
                service.SetStatusAsync(AdminId, target.Id!.Value, UserAction(action, "   "), null, default));
            Assert.Equal("VALIDATION_FAILED", blank.Code);

            var missing = await Assert.ThrowsAsync<AuthException>(() =>
                service.SetStatusAsync(AdminId, target.Id!.Value, UserAction(action, ""), null, default));
            Assert.Equal("VALIDATION_FAILED", missing.Code);
        }

        foreach (var action in new[] { "DISABLE_ACCOUNT", "RE_ENABLE_ACCOUNT" })
        {
            var blank = await Assert.ThrowsAsync<AuthException>(() =>
                service.SetAccountStatusAsync(AdminId, target.Id!.Value, targetAccount.Id!.Value,
                    AccountAction(action, " "), null, default));
            Assert.Equal("VALIDATION_FAILED", blank.Code);
        }
    }

    [Fact]
    public async Task LockAndDisableAreIndependentAndNeverClearTimedLock()
    {
        await service.SetStatusAsync(AdminId, target.Id!.Value, UserAction("LOCK_USER"), null, default);
        await service.SetStatusAsync(AdminId, target.Id!.Value, UserAction("DISABLE_USER"), null, default);
        Assert.NotNull(target.AdminLockedAt);
        Assert.NotNull(target.AdminDisabledAt);

        var timedLock = clock.Now.AddMinutes(30);
        target.LockedUntil = timedLock;
        await service.SetStatusAsync(AdminId, target.Id!.Value, UserAction("UNLOCK_USER"), null, default);

        Assert.Null(target.AdminLockedAt);
        Assert.Null(target.AdminLockedReason);
        Assert.NotNull(target.AdminDisabledAt);
        Assert.Equal(timedLock, target.LockedUntil);

        await service.SetStatusAsync(AdminId, target.Id!.Value, UserAction("RE_ENABLE_USER"), null, default);
        Assert.Null(target.AdminDisabledAt);
        Assert.Equal(timedLock, target.LockedUntil);
        Assert.Equal(UserStatus.Active, target.Status);
    }

    [Fact]
    public async Task SoleAdminGuardPrecedesAccountLookup()
    {
        target.Accounts.Add(new Account
        {
            Id = Guid.NewGuid(), UserId = target.Id!.Value, RoleCode = "PLATFORM_ADMIN", Status = "ACTIVE"
        });

        var randomAccount = await Assert.ThrowsAsync<AuthException>(() =>
            service.SetAccountStatusAsync(AdminId, target.Id!.Value, Guid.NewGuid(),
                AccountAction("DISABLE_ACCOUNT"), null, default));
        Assert.Equal("ADMIN_ACCOUNT_PROTECTED", randomAccount.Code);
        Assert.Equal(409, randomAccount.StatusCode);

        var self = await Assert.ThrowsAsync<AuthException>(() =>
            service.SetStatusAsync(AdminId, AdminId, UserAction("LOCK_USER"), null, default));
        Assert.Equal("ADMIN_ACCOUNT_PROTECTED", self.Code);

        var selfAccount = await Assert.ThrowsAsync<AuthException>(() =>
            service.SetAccountStatusAsync(AdminId, AdminId, Guid.NewGuid(),
                AccountAction("DISABLE_ACCOUNT"), null, default));
        Assert.Equal("ADMIN_ACCOUNT_PROTECTED", selfAccount.Code);
    }

    [Fact]
    public async Task PendingApprovalAndUnknownTargetsAreRejected()
    {
        target.Status = UserStatus.PendingApproval;
        var pending = await Assert.ThrowsAsync<AuthException>(() =>
            service.SetStatusAsync(AdminId, target.Id!.Value, UserAction("LOCK_USER"), null, default));
        Assert.Equal("INVALID_STATUS_TRANSITION", pending.Code);
        Assert.Equal(409, pending.StatusCode);

        var missing = await Assert.ThrowsAsync<AuthException>(() =>
            service.SetStatusAsync(AdminId, Guid.NewGuid(), UserAction("LOCK_USER"), null, default));
        Assert.Equal("USER_NOT_FOUND", missing.Code);
        Assert.Equal(404, missing.StatusCode);

        var missingAccount = await Assert.ThrowsAsync<AuthException>(() =>
            service.SetAccountStatusAsync(AdminId, target.Id!.Value, Guid.NewGuid(),
                AccountAction("DISABLE_ACCOUNT"), null, default));
        Assert.Equal("ACCOUNT_NOT_FOUND", missingAccount.Code);
        Assert.Equal(404, missingAccount.StatusCode);
    }

    [Fact]
    public async Task IdempotencyReplaysWithoutMutationAndConflictsOnDifferentInput()
    {
        var first = await service.SetStatusAsync(AdminId, target.Id!.Value,
            UserAction("LOCK_USER", "policy", "key-1"), null, default);
        var lockedAt = target.AdminLockedAt;
        var revocations = store.UserRevocations;
        var staged = store.Staged.Count;

        var replay = await service.SetStatusAsync(AdminId, target.Id!.Value,
            UserAction("LOCK_USER", "policy", "key-1"), null, default);

        Assert.Equal(first.Status, replay.Status);
        Assert.Equal(lockedAt, target.AdminLockedAt);
        Assert.Equal(revocations, store.UserRevocations);
        Assert.Equal(staged, store.Staged.Count);

        var conflict = await Assert.ThrowsAsync<AuthException>(() =>
            service.SetStatusAsync(AdminId, target.Id!.Value,
                UserAction("DISABLE_USER", "policy", "key-1"), null, default));
        Assert.Equal("IDEMPOTENCY_CONFLICT", conflict.Code);
        Assert.Equal(409, conflict.StatusCode);
    }

    [Fact]
    public async Task AccountActionsUseScopedRevocationOnly()
    {
        await service.SetAccountStatusAsync(AdminId, target.Id!.Value, targetAccount.Id!.Value,
            AccountAction("DISABLE_ACCOUNT"), null, default);

        Assert.Equal(0, store.UserRevocations);
        Assert.Equal(1, store.AccountRevocations);
        Assert.Equal(targetAccount.Id, store.LastRevokedAccountId);
        Assert.NotNull(targetAccount.AdminDisabledAt);
        Assert.Equal(clock.Now, targetAccount.ModifiedOn);

        var active = await Assert.ThrowsAsync<AuthException>(() =>
            service.SetAccountStatusAsync(AdminId, target.Id!.Value, targetAccount.Id!.Value,
                AccountAction("DISABLE_ACCOUNT"), null, default));
        Assert.Equal("INVALID_STATUS_TRANSITION", active.Code);

        await service.SetAccountStatusAsync(AdminId, target.Id!.Value, targetAccount.Id!.Value,
            AccountAction("RE_ENABLE_ACCOUNT"), null, default);
        Assert.Null(targetAccount.AdminDisabledAt);
        Assert.Null(targetAccount.AdminDisabledReason);

        await service.SetStatusAsync(AdminId, target.Id!.Value, UserAction("LOCK_USER"), null, default);
        Assert.Equal(1, store.UserRevocations);
        Assert.Equal(1, store.AccountRevocations);
    }

    [Fact]
    public async Task AuditEventIsStagedWithCorrelationAndNoSecrets()
    {
        await service.SetStatusAsync(AdminId, target.Id!.Value, UserAction("LOCK_USER"), null, default);

        var audit = Assert.Single(store.AuditEvents);
        Assert.Equal(AdminId, audit.ActorUserId);
        Assert.Equal("ADMIN", audit.ActorRole);
        Assert.Equal(target.Id, audit.TargetUserId);
        Assert.Null(audit.TargetAccountId);
        Assert.Equal("USER", audit.Scope);
        Assert.Equal("LOCK_USER", audit.Action);
        Assert.Equal("policy", audit.Reason);
        Assert.Equal(1, audit.RevokedSessionCount);
        Assert.Equal(1, store.Saves);
        Assert.False(string.IsNullOrWhiteSpace(audit.CorrelationId));
        if (Activity.Current is null) Assert.Equal("trace-123", audit.CorrelationId);

        var payload = audit.PriorStateJson + audit.ResultingStateJson;
        Assert.DoesNotContain("password", payload, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("token", payload, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("secret", payload, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("isAdminLocked", payload);
    }
}