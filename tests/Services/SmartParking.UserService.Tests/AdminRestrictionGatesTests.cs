using SmartParking.UserService.Domain.Entities;
using SmartParking.UserService.Domain.Enum;
using UserService.Application.Authorization;
using UserService.Application.Common.Interfaces.Persistence;
using UserService.Application.Common.Models.Exceptions;
using UserService.Application.Services;
using UserService.Application.Usecase.Session;
using Xunit;

namespace SmartParking.UserService.Tests;

public sealed class AdminRestrictionGatesTests
{
    [Fact]
    public async Task PasswordLoginRevealsRestrictionOnlyAfterPasswordVerification()
    {
        var fixture = new AuthTestFixture();
        var now = fixture.Clock.Now;

        fixture.User.AdminLockedAt = now;
        var blocked = await fixture.SignIn();
        Assert.False(blocked.IsSuccess);
        Assert.Equal("ACCOUNT_LOCKED", blocked.ErrorCode);

        var wrong = await fixture.SignIn("Wrong@123");
        Assert.False(wrong.IsSuccess);
        Assert.Equal("AUTH_FAILED", wrong.ErrorCode);
        Assert.Equal(now, fixture.User.AdminLockedAt);

        fixture.User.AdminLockedAt = null;
        fixture.User.AdminDisabledAt = now;
        var disabled = await fixture.SignIn();
        Assert.False(disabled.IsSuccess);
        Assert.Equal("USER_DISABLED", disabled.ErrorCode);
    }

    [Fact]
    public async Task TimedLockExpiryNeverClearsAdministratorFlags()
    {
        var fixture = new AuthTestFixture();
        var now = fixture.Clock.Now;
        fixture.User.Status = UserStatus.Locked;
        fixture.User.LockedUntil = now.AddMinutes(-1);
        fixture.User.AdminLockedAt = now.AddHours(-2);

        var result = await fixture.SignIn();

        Assert.False(result.IsSuccess);
        Assert.Equal("ACCOUNT_LOCKED", result.ErrorCode);
        Assert.Equal(UserStatus.Active, fixture.User.Status);
        Assert.Null(fixture.User.LockedUntil);
        Assert.Equal(now.AddHours(-2), fixture.User.AdminLockedAt);
    }

    [Fact]
    public async Task DisabledAccountBlocksLoginButOnlyThatAccountRefreshes()
    {
        var fixture = new AuthTestFixture();
        var now = fixture.Clock.Now;
        var driverAccount = fixture.User.Accounts.Single();
        var ownerAccount = new Account
        {
            Id = Guid.Parse("33333333-3333-3333-3333-333333333333"), UserId = fixture.User.Id!.Value,
            User = fixture.User, RoleCode = "BUSINESS_OWNER", Status = "ACTIVE"
        };
        fixture.User.Accounts.Add(ownerAccount);

        var driverSession = await fixture.Auth.CreateAsync(fixture.User, default);
        await fixture.Sessions.AddAsync(new AuthSession
        {
            Id = Guid.NewGuid(), UserId = fixture.User.Id!.Value, AccountId = ownerAccount.Id,
            AccessTokenId = Guid.NewGuid(), TokenHash = AuthSessionService.HashRefreshToken("owner-refresh"),
            CreatedAt = now, LastRefreshedAt = now, AccessExpiresAt = now.AddHours(1),
            ExpiresAt = now.AddDays(7)
        }, default);

        ownerAccount.AdminDisabledAt = now;
        var handler = new RefreshCommandHandler(fixture, fixture.Sessions, fixture.Auth, fixture.Clock);

        await Assert.ThrowsAsync<AuthException>(() =>
            handler.Handle(new RefreshCommand("owner-refresh"), default));
        var refreshed = await handler.Handle(new RefreshCommand(driverSession.RefreshToken), default);
        Assert.NotNull(refreshed);

        fixture.User.AdminDisabledAt = now;
        await Assert.ThrowsAsync<AuthException>(() =>
            handler.Handle(new RefreshCommand(refreshed.RefreshToken), default));
    }

    [Fact]
    public async Task CurrentUserQueryRejectsAdministratorAndTimedRestrictions()
    {
        var fixture = new AuthTestFixture();
        var handler = new GetCurrentUserQueryHandler(fixture, fixture.Clock);
        var query = new GetCurrentUserQuery(fixture.User.Id!.Value);

        Assert.NotNull(await handler.Handle(query, default));

        fixture.User.AdminLockedAt = fixture.Clock.Now;
        Assert.Null(await handler.Handle(query, default));

        fixture.User.AdminLockedAt = null;
        fixture.User.LockedUntil = fixture.Clock.Now.AddMinutes(10);
        Assert.Null(await handler.Handle(query, default));
    }

    [Fact]
    public void CurrentAccessPolicyRejectsAdministratorAndAccountRestrictions()
    {
        var fixture = new AuthTestFixture();
        var user = fixture.User;
        var account = user.Accounts.Single();
        var token = Guid.NewGuid();
        var session = new AuthSession
        {
            Id = Guid.NewGuid(), UserId = user.Id!.Value, AccountId = account.Id, AccessTokenId = token,
            CreatedAt = fixture.Clock.Now, AccessExpiresAt = fixture.Clock.Now.AddHours(1),
            ExpiresAt = fixture.Clock.Now.AddDays(7)
        };
        var state = new CurrentAccessState(user, account, session, account.RoleCode);
        var actor = new TestCurrentActor(user.Id, "driver", account.Id, token);

        Assert.NotNull(CurrentAccessPolicy.RequireCurrentAccess(state, actor, fixture.Clock));

        user.AdminLockedAt = fixture.Clock.Now;
        Assert.Throws<AuthException>(() => { _ = CurrentAccessPolicy.RequireCurrentAccess(state, actor, fixture.Clock); });
        user.AdminLockedAt = null;

        user.AdminDisabledAt = fixture.Clock.Now;
        Assert.Throws<AuthException>(() => { _ = CurrentAccessPolicy.RequireCurrentAccess(state, actor, fixture.Clock); });
        user.AdminDisabledAt = null;

        account.AdminDisabledAt = fixture.Clock.Now;
        Assert.Throws<AuthException>(() => { _ = CurrentAccessPolicy.RequireCurrentAccess(state, actor, fixture.Clock); });
    }
}