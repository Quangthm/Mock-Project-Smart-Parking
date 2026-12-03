using Microsoft.Extensions.Logging.Abstractions;
using SmartParking.NotificationAuditService.Application.Contracts.Audit;
using SmartParking.UserService.Domain.Entities;
using SmartParking.UserService.Domain.Enum;
using UserService.Application.Common.Interfaces.Services;
using UserService.Application.DTOs;
using UserService.Application.Services;

namespace SmartParking.UserService.Tests;

public sealed class UserManagementServiceOutboxTests
{
    private static readonly Guid AdminId = Guid.Parse("aaaaaaaa-1111-1111-1111-111111111111");
    private static readonly Guid AdminAccountId = Guid.Parse("bbbbbbbb-1111-1111-1111-111111111111");

    [Fact]
    public async Task EveryMutationPublishesAnAuditProjectionAlignedWithItsAuditEvent()
    {
        var cases = new (string Action, bool Account, Action<Harness>? Prepare)[]
        {
            ("LOCK_USER", false, null),
            ("UNLOCK_USER", false, h => h.Target.AdminLockedAt = h.Clock.Now),
            ("DISABLE_USER", false, null),
            ("RE_ENABLE_USER", false, h => h.Target.AdminDisabledAt = h.Clock.Now),
            ("DISABLE_ACCOUNT", true, null),
            ("RE_ENABLE_ACCOUNT", true, h => h.TargetAccount.AdminDisabledAt = h.Clock.Now)
        };

        foreach (var (action, accountScoped, prepare) in cases)
        {
            var harness = new Harness();
            prepare?.Invoke(harness);
            if (accountScoped)
                await harness.Service.SetAccountStatusAsync(AdminId, harness.Target.Id!.Value,
                    harness.TargetAccount.Id!.Value,
                    new AccountStatusActionRequest { Action = action, Reason = "policy" }, null, default);
            else
                await harness.Service.SetStatusAsync(AdminId, harness.Target.Id!.Value,
                    new UserStatusActionRequest { Action = action, Reason = "policy" }, null, default);

            var audit = Assert.Single(harness.Store.AuditEvents);
            var projection = Assert.Single(harness.Publisher.Messages.OfType<AuditProjectionEvent>());
            Assert.Equal(audit.EventId, projection.EventId);
            Assert.Equal("UserService", projection.OriginatingService);
            Assert.Equal(action, projection.Action);
            Assert.Equal("policy", harness.Store.AuditEvents[0].Reason);
            Assert.Equal(accountScoped ? "Account" : "User", projection.ResourceType);
            Assert.Equal(accountScoped ? harness.TargetAccount.Id!.Value : harness.Target.Id!.Value,
                projection.ResourceId);
            Assert.DoesNotContain("password", projection.Details, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("token", projection.Details, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("secret", projection.Details, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(1, harness.Store.Staged.Count);
        }
    }

    [Fact]
    public async Task ReplayingTheSameIdempotencyKeyPublishesAndNotifiesNothingNew()
    {
        var harness = new Harness();
        var body = new UserStatusActionRequest { Action = "LOCK_USER", Reason = "policy" };

        await harness.Service.SetStatusAsync(AdminId, harness.Target.Id!.Value, body, "key-1", default);
        var notifications = harness.Recorded.Notifications.Count;

        var replay = await harness.Service.SetStatusAsync(AdminId, harness.Target.Id!.Value, body,
            "key-1", default);

        Assert.NotNull(replay);
        Assert.Single(harness.Store.AuditEvents);
        Assert.Single(harness.Publisher.Messages.OfType<AuditProjectionEvent>());
        Assert.Equal(notifications, harness.Recorded.Notifications.Count);
        Assert.Equal(1, harness.Store.Saves);
    }

    [Fact]
    public async Task RevokingMutationsNotifyTheExactScopeAndReason()
    {
        var harness = new Harness();
        await harness.Service.SetStatusAsync(AdminId, harness.Target.Id!.Value,
            new UserStatusActionRequest { Action = "LOCK_USER", Reason = "policy" }, null, default);
        await harness.Service.SetStatusAsync(AdminId, harness.Target.Id!.Value,
            new UserStatusActionRequest { Action = "DISABLE_USER", Reason = "policy" }, null, default);
        await harness.Service.SetAccountStatusAsync(AdminId, harness.Target.Id!.Value,
            harness.TargetAccount.Id!.Value,
            new AccountStatusActionRequest { Action = "DISABLE_ACCOUNT", Reason = "policy" }, null, default);

        Assert.Equal(3, harness.Recorded.Notifications.Count);
        Assert.All(harness.Recorded.Notifications,
            notification => Assert.Equal(harness.Target.Id!.Value, notification.UserId));
        Assert.Equal(new[] { "USER_LOCKED", "USER_DISABLED", "ACCOUNT_DISABLED" },
            harness.Recorded.Notifications.Select(notification => notification.ReasonCode));
        Assert.Equal(new[] { "USER", "USER", "ACCOUNT" },
            harness.Recorded.Notifications.Select(notification => notification.Scope));
        Assert.Null(harness.Recorded.Notifications[0].AccountId);
        Assert.Null(harness.Recorded.Notifications[1].AccountId);
        Assert.Equal(harness.TargetAccount.Id!.Value, harness.Recorded.Notifications[2].AccountId);
    }

    [Fact]
    public async Task UnlockAndReEnableNeverNotify()
    {
        var harness = new Harness();
        harness.Target.AdminLockedAt = harness.Clock.Now;
        await harness.Service.SetStatusAsync(AdminId, harness.Target.Id!.Value,
            new UserStatusActionRequest { Action = "UNLOCK_USER", Reason = "policy" }, null, default);
        harness.Target.AdminDisabledAt = harness.Clock.Now;
        await harness.Service.SetStatusAsync(AdminId, harness.Target.Id!.Value,
            new UserStatusActionRequest { Action = "RE_ENABLE_USER", Reason = "policy" }, null, default);
        harness.TargetAccount.AdminDisabledAt = harness.Clock.Now;
        await harness.Service.SetAccountStatusAsync(AdminId, harness.Target.Id!.Value,
            harness.TargetAccount.Id!.Value,
            new AccountStatusActionRequest { Action = "RE_ENABLE_ACCOUNT", Reason = "policy" }, null, default);

        Assert.Empty(harness.Recorded.Notifications);
        Assert.Equal(3, harness.Publisher.Messages.OfType<AuditProjectionEvent>().Count());
    }

    [Fact]
    public async Task NotifierFailureNeverFailsTheCommittedMutation()
    {
        var harness = new Harness(new ThrowingAccessRevocationNotifier());

        var result = await harness.Service.SetStatusAsync(AdminId, harness.Target.Id!.Value,
            new UserStatusActionRequest { Action = "LOCK_USER", Reason = "policy" }, null, default);

        Assert.NotNull(result);
        Assert.Equal(1, harness.Store.Saves);
        Assert.Single(harness.Store.AuditEvents);
        Assert.Single(harness.Publisher.Messages.OfType<AuditProjectionEvent>());
        Assert.Equal(1, harness.Store.UserRevocations);
    }

    private sealed class Harness
    {
        public TestClock Clock { get; } = new();
        public FakeIdentityWorkflowStore Store { get; } = new();
        public RecordingEventPublisher Publisher { get; } = new();
        public RecordingAccessRevocationNotifier Recorded { get; } = new();
        public User Admin { get; }
        public Account AdminAccount { get; }
        public User Target { get; }
        public Account TargetAccount { get; }
        public UserManagementService Service { get; }

        public Harness(IAccessRevocationNotifier? notifier = null)
        {
            Admin = new User
            {
                Id = AdminId, Email = "admin@example.test", FullName = "Admin",
                Status = UserStatus.Active, EmailVerifiedAt = DateTimeOffset.UnixEpoch
            };
            AdminAccount = new Account
            {
                Id = AdminAccountId, UserId = AdminId, RoleCode = "ADMIN", Status = "ACTIVE"
            };
            Admin.Accounts.Add(AdminAccount);
            Target = new User
            {
                Id = Guid.NewGuid(), Email = "target@example.test", FullName = "Target",
                Status = UserStatus.Active, EmailVerifiedAt = DateTimeOffset.UnixEpoch
            };
            TargetAccount = new Account
            {
                Id = Guid.NewGuid(), UserId = Target.Id!.Value, RoleCode = "DRIVER", Status = "ACTIVE"
            };
            Target.Accounts.Add(TargetAccount);
            Store.Users[AdminId] = Admin;
            Store.Users[Target.Id!.Value] = Target;
            Service = new UserManagementService(Store, Clock,
                new FakeAccountAuthorizationService(Admin, AdminAccount),
                new StubCorrelationIdAccessor("trace-123"), Publisher, notifier ?? Recorded,
                NullLogger<UserManagementService>.Instance);
        }
    }
}