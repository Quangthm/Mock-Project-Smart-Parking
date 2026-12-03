using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;
using SmartParking.UserService.Domain.Entities;
using SmartParking.UserService.Domain.Enum;
using UserService.API.Hubs;
using UserService.Application.Common.Interfaces.Persistence;
using UserService.Application.Common.Interfaces.Services;

namespace SmartParking.UserService.Tests;

public sealed class UserAccessHubTests
{
    private static readonly Guid UserId = Guid.Parse("11111111-2222-3333-4444-555555555555");
    private static readonly Guid AccountId = Guid.Parse("66666666-7777-8888-9999-aaaaaaaaaaaa");
    private static readonly Guid TokenId = Guid.Parse("bbbbbbbb-cccc-dddd-eeee-ffffffffffff");

    [Fact]
    public async Task ConnectsAndJoinsUserAndAccountGroupsWhenEverythingIsValid()
    {
        var fixture = new HubFixture();

        await fixture.Hub.OnConnectedAsync();

        Assert.False(fixture.Context.Aborted);
        Assert.Equal(new[] { $"user:{UserId:N}", $"account:{AccountId:N}" }, fixture.Groups.Added);
    }

    [Fact]
    public async Task AbortsAndJoinsNothingWhenTheSessionIsNoLongerActive()
    {
        var fixture = new HubFixture(sessionActive: false);

        await fixture.Hub.OnConnectedAsync();

        Assert.True(fixture.Context.Aborted);
        Assert.Empty(fixture.Groups.Added);
    }

    [Fact]
    public async Task AbortsWhenTheAccountClaimIsMissing()
    {
        var fixture = new HubFixture(withAccountClaim: false);

        await fixture.Hub.OnConnectedAsync();

        Assert.True(fixture.Context.Aborted);
        Assert.Empty(fixture.Groups.Added);
    }

    [Fact]
    public async Task AbortsWhenTheUserIsAdministrativelyRestricted()
    {
        var fixture = new HubFixture(user: user => user.AdminLockedAt = DateTimeOffset.UnixEpoch);

        await fixture.Hub.OnConnectedAsync();

        Assert.True(fixture.Context.Aborted);
        Assert.Empty(fixture.Groups.Added);
    }

    [Fact]
    public async Task AbortsWhenTheAccountIsAdministrativelyDisabled()
    {
        var fixture = new HubFixture(account: account => account.AdminDisabledAt = DateTimeOffset.UnixEpoch);

        await fixture.Hub.OnConnectedAsync();

        Assert.True(fixture.Context.Aborted);
        Assert.Empty(fixture.Groups.Added);
    }

    [Fact]
    public async Task AbortsWhenTheAccessTokenHasExpired()
    {
        var fixture = new HubFixture(expired: true);

        await fixture.Hub.OnConnectedAsync();

        Assert.True(fixture.Context.Aborted);
        Assert.Empty(fixture.Groups.Added);
    }

    [Fact]
    public async Task AbortsWhenTheAccountRoleIsNotMapped()
    {
        var fixture = new HubFixture(account: account => account.RoleCode = "UNKNOWN_ROLE");

        await fixture.Hub.OnConnectedAsync();

        Assert.True(fixture.Context.Aborted);
        Assert.Empty(fixture.Groups.Added);
    }

    private sealed class HubFixture
    {
        public FakeContext Context { get; }
        public FakeGroups Groups { get; } = new();
        public UserAccessHub Hub { get; }

        public HubFixture(bool sessionActive = true, bool withAccountClaim = true, bool expired = false,
            Action<User>? user = null, Action<Account>? account = null)
        {
            var clock = new TestClock { Now = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero) };
            var userEntity = new User
            {
                Id = UserId, Email = "hub@example.test", FullName = "Hub User",
                Status = UserStatus.Active, EmailVerifiedAt = DateTimeOffset.UnixEpoch
            };
            var accountEntity = new Account
            {
                Id = AccountId, UserId = UserId, RoleCode = "DRIVER", Status = "ACTIVE"
            };
            userEntity.Accounts.Add(accountEntity);
            user?.Invoke(userEntity);
            account?.Invoke(accountEntity);
            var session = new AuthSession
            {
                Id = Guid.NewGuid(), UserId = UserId, AccountId = AccountId, AccessTokenId = TokenId,
                AccessExpiresAt = expired ? clock.Now.AddMinutes(-5) : clock.Now.AddHours(1),
                ExpiresAt = clock.Now.AddDays(7), CreatedAt = clock.Now
            };

            Context = new FakeContext(Claims(withAccountClaim));
            var store = new HubAccessStore(new CurrentAccessState(userEntity, accountEntity, session,
                accountEntity.RoleCode));
            Hub = new UserAccessHub(new HubSessions { Active = sessionActive }, store, clock)
            {
                Context = Context,
                Groups = Groups
            };
        }

        private static ClaimsPrincipal Claims(bool withAccountClaim)
        {
            var claims = new List<Claim>
            {
                new(JwtRegisteredClaimNames.Sub, UserId.ToString()),
                new(JwtRegisteredClaimNames.Jti, TokenId.ToString())
            };
            if (withAccountClaim) claims.Add(new("account_id", AccountId.ToString()));
            return new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
        }
    }

    private sealed class FakeContext(ClaimsPrincipal? user) : HubCallerContext
    {
        public bool Aborted { get; private set; }
        public override string ConnectionId => "connection-1";
        public override string? UserIdentifier => null;
        public override ClaimsPrincipal? User => user;
        public override IDictionary<object, object?> Items { get; } = new Dictionary<object, object?>();
        public override IFeatureCollection Features { get; } = new FeatureCollection();
        public override CancellationToken ConnectionAborted => CancellationToken.None;
        public override void Abort() => Aborted = true;
    }

    private sealed class FakeGroups : IGroupManager
    {
        public List<string> Added { get; } = [];

        public Task AddToGroupAsync(string connectionId, string groupName,
            CancellationToken cancellationToken = default)
        {
            Added.Add(groupName);
            return Task.CompletedTask;
        }

        public Task RemoveFromGroupAsync(string connectionId, string groupName,
            CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class HubSessions : IAuthSessionStore
    {
        public bool Active { get; set; } = true;

        public Task AddAsync(AuthSession session, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task<bool> IsActiveAsync(Guid accessTokenId, Guid userId,
            CancellationToken cancellationToken) => Task.FromResult(Active);

        public Task<bool> IsActiveAsync(Guid accessTokenId, Guid userId, Guid accountId,
            CancellationToken cancellationToken) => Task.FromResult(Active);

        public Task<AuthSession?> FindByRefreshHashAsync(string hash,
            CancellationToken cancellationToken) => Task.FromResult<AuthSession?>(null);

        public Task<bool> RotateAsync(AuthSession previous, Guid accessTokenId, string tokenHash,
            DateTimeOffset accessExpiresAt, CancellationToken cancellationToken) => Task.FromResult(false);

        public Task<bool> RevokeAsync(Guid accessTokenId, Guid userId, string tokenHash,
            CancellationToken cancellationToken) => Task.FromResult(false);
    }

    private sealed class HubAccessStore(CurrentAccessState? state) : ICurrentAccessStore
    {
        public Task<CurrentAccessState?> LoadCurrentAsync(Guid accountId, Guid accessTokenId,
            CancellationToken cancellationToken) => Task.FromResult(state);

        public Task<CurrentAccessState?> LockCurrentAsync(Guid accountId, Guid accessTokenId,
            CancellationToken cancellationToken) => Task.FromResult(state);
    }
}