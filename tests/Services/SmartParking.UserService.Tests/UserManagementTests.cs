using UserService.API;
using Microsoft.Extensions.Configuration;
using UserService.Infrastructure.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using SmartParking.UserService.Domain.Entities;
using SmartParking.UserService.Domain.Enum;
using UserService.API.Controllers;
using UserService.API.Extensions;
using UserService.API.Middleware;
using UserService.Application;
using UserService.Application.Common.Interfaces.Persistence;
using UserService.Application.Common.Interfaces.MessageBroker;
using UserService.Application.Common.Interfaces.Services;
using UserService.Application.Common.Models.Exceptions;
using UserService.Application.DTOs;
using UserService.Application.Services;
using UserService.Application.Common.Models.JwT;
using UserService.Application.Usecase.Login;
using UserService.Application.Usecase.Session;
using UserService.Persistence;
using UserService.Persistence.Repositories;

namespace SmartParking.UserService.Tests;

public sealed class UserManagementTests
{
    private sealed class FakeUsers : IUserManagementService
    {
        public int Calls;
        public Guid? AdminId;
        private readonly ManagedUserDto user = new(Guid.NewGuid(), "Driver", "driver@example.com", null,
            ["driver"], "active", DateTimeOffset.UtcNow, null,
            false, null, null, false, null, null, false,
            [new ManagedAccountDto(Guid.NewGuid(), "driver", "DRIVER", "active", null, null,
                false, null, null, DateTimeOffset.UtcNow)]);
        public Task<ManagedUsersPage> ListAsync(Guid adminId, UserSearchDto query, CancellationToken ct)
        { Calls++; AdminId = adminId; return Task.FromResult(new ManagedUsersPage([user], 1, query.Page, query.PageSize)); }
        public Task<ManagedUserDetail> GetAsync(Guid adminId, Guid id, CancellationToken ct)
        { Calls++; AdminId = adminId; return Task.FromResult(new ManagedUserDetail(user, [])); }
        public Task<ManagedUserDto> SetStatusAsync(Guid adminId, Guid id, UserStatusActionRequest body,
            string? idempotencyKey, CancellationToken ct)
        {
            Calls++; AdminId = adminId;
            var locked = body.Action is "LOCK_USER" or "DISABLE_USER";
            return Task.FromResult(user with
            {
                Status = locked ? "locked" : "active",
                IsAdminLocked = body.Action == "LOCK_USER",
                IsAdminDisabled = body.Action == "DISABLE_USER"
            });
        }
        public Task<ManagedUserDto> SetAccountStatusAsync(Guid adminId, Guid id, Guid accountId,
            AccountStatusActionRequest body, string? idempotencyKey, CancellationToken ct)
        { Calls++; AdminId = adminId; return Task.FromResult(user); }
    }

    [Fact]
    public async Task HttpAuthorizationValidationAndSecretFreeContract()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.Logging.ClearProviders();
        builder.WebHost.UseTestServer();
        builder.Services.AddControllers().AddApplicationPart(typeof(UsersController).Assembly);
        builder.Services.AddApiErrorResponses();
        builder.Services.AddApiCurrentActor();
        builder.Services.AddApplicationServices(builder.Configuration.GetSection("AuthenticationPolicy").Get<global::UserService.Application.Common.Models.JwT.AuthenticationPolicy>() ?? new());
        FailFastOperationsParkingHistoryClient.Register(builder.Services);
        builder.Services.AddSingleton<IVehicleRepository, UnsupportedVehicleRepository>();
        builder.Services.AddSingleton<IRegistrationClaimRepository, UnsupportedVehicleRepository>();
        builder.Services.AddSingleton<IIdentityAccessRepository, UnusedIdentityRepository>();
        builder.Services.AddSingleton<IParkingDirectory, TestParkingDirectory>();
        builder.Services.AddSingleton<IWorkflowProtector, TestWorkflowProtector>();
        builder.Services.AddJWTAuthentication(builder.Configuration, true);
        builder.Services.AddAuthorization();
        var fixture = new AuthTestFixture();
        TestAuthorization.AddServices(builder.Services, fixture);
        builder.Services.AddSingleton<IUnitOfWork>(fixture);
        builder.Services.AddSingleton<ICurrentAccessStore>(fixture);
        builder.Services.AddSingleton<IEventPublisher, RecordingProfilePublisher>();
        builder.Services.AddSingleton<IAuthSessionStore>(fixture.Sessions);
        builder.Services.AddSingleton<IPasswordService, BcryptPasswordService>();
        builder.Services.AddSingleton<TimeProvider>(fixture.Clock);
        var users = new FakeUsers();
        builder.Services.AddSingleton<IUserManagementService>(users);
        await using var app = builder.Build();
        app.UseRouting();
        app.UseApiErrorResponses();
        app.UseAuthentication(); app.UseAuthorization(); app.MapControllers();
        await app.StartAsync();
        using var client = app.GetTestClient();
        var id = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        async Task Login()
        {
            var response = await client.PostAsJsonAsync("/api/auth/login", new { email = "driver@gmail.com", password = "Password@123" });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var data = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
            client.DefaultRequestHeaders.Authorization = new("Bearer", data.GetProperty("accessToken").GetString());
        }
        var action = new { action = "LOCK_USER", reason = "manual lock" };
        foreach (var path in new[] { "/api/users", $"/api/users/{id}" })
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PatchAsJsonAsync($"/api/users/{id}/status", action)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.PatchAsJsonAsync($"/api/users/{id}/accounts/{accountId}/status",
                new { action = "DISABLE_ACCOUNT", reason = "test" })).StatusCode);
        await Login();
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/users")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/users/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PatchAsJsonAsync($"/api/users/{id}/status", action)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await client.PatchAsJsonAsync($"/api/users/{id}/accounts/{accountId}/status",
                new { action = "DISABLE_ACCOUNT", reason = "test" })).StatusCode);
        Assert.Equal(0, users.Calls);
        fixture.User.Accounts.Single().RoleCode = "PLATFORM_ADMIN";
        await Login();
        foreach (var query in new[] { "page=0", "pageSize=101", "role=superuser", "page=oops" })
            Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/users?" + query)).StatusCode);
        foreach (var body in new object[]
                 {
                     new { status = "locked" },
                     new { action = "LOCK_USER" },
                     new { action = "LOCK_USER", reason = "" },
                     new { action = "LOCK_USER", reason = "   " },
                     new { action = "NUKE", reason = "x" },
                     new { action = "LOCK_USER", reason = "x", extra = 1 }
                 })
            Assert.Equal(HttpStatusCode.BadRequest,
                (await client.PatchAsJsonAsync($"/api/users/{id}/status", body)).StatusCode);
        Assert.Equal(0, users.Calls);
        var list = await client.GetAsync("/api/users?role=driver&status=active&page=1&pageSize=20");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        Assert.Contains("no-store", list.Headers.CacheControl!.ToString());
        var text = await list.Content.ReadAsStringAsync();
        Assert.Contains("accounts", text);
        Assert.Contains("isProtectedAdmin", text);
        Assert.DoesNotContain("password", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("token", text, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/users/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PatchAsJsonAsync($"/api/users/{id}/status", action)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await client.PatchAsJsonAsync($"/api/users/{id}/accounts/{accountId}/status",
                new { action = "DISABLE_ACCOUNT", reason = "test" })).StatusCode);
        Assert.Equal(fixture.User.Id, users.AdminId);
        fixture.User.Status = UserStatus.Locked;
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/users")).StatusCode);
        fixture.User.Status = UserStatus.Active;
        fixture.User.Accounts.Single().RoleCode = "BUSINESS_OWNER";
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/users")).StatusCode);
    }

    [PostgresFact, Trait("Category", "Postgres")]
    public async Task RealDatabaseSearchTransitionsAuditAndSessionRevocation()
    {
        var input = Environment.GetEnvironmentVariable("SMARTPARK_AUTH_TEST_CONNECTION")!;
        var database = "smartpark_auth_test_" + Guid.NewGuid().ToString("N");
        await using var connection = new NpgsqlConnection(input);
        await connection.OpenAsync();
        await new NpgsqlCommand($"CREATE DATABASE \"{database}\"", connection).ExecuteNonQueryAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(new NpgsqlConnectionStringBuilder(input) { Database = database }.ConnectionString).Options;
        var clock = new TestClock();
        var adminId = Guid.NewGuid(); var admin2Id = Guid.NewGuid();
        var pendingId = Guid.NewGuid(); var deletedId = Guid.NewGuid(); Guid driverId;
        var tokenId = Guid.NewGuid(); var ownerTokenId = Guid.NewGuid(); Guid ownerAccountId;
        async Task<LoginResult> LoginDriver(string password = "Password@123")
        {
            await using var db = new AppDbContext(options);
            var jwt = new JwtOptions { Issuer = "users-test", Audience = "users-test" };
            using var keys = new JwtKeyProvider(jwt, true);
            var sessions = new PostgresAuthSessionStore(db, clock);
            var policy = new AuthenticationPolicy();
            var tokens = new AccessTokenService(jwt, keys, sessions, clock);
            var handler = new LoginCommandHandler(new UnitOfWork(db, new UserRepository(db)), new BcryptPasswordService(),
                new AuthSessionService(tokens, sessions, policy, clock), policy, clock);
            return await handler.Handle(new() { Email = "driver@gmail.com", Password = password }, default);
        }
        async Task<UserSessionDto> RefreshToken(string token)
        {
            await using var db = new AppDbContext(options);
            var jwt = new JwtOptions { Issuer = "users-test", Audience = "users-test" };
            using var keys = new JwtKeyProvider(jwt, true);
            var sessions = new PostgresAuthSessionStore(db, clock);
            var policy = new AuthenticationPolicy();
            var tokens = new AccessTokenService(jwt, keys, sessions, clock);
            var handler = new RefreshCommandHandler(new UnitOfWork(db, new UserRepository(db)), sessions,
                new AuthSessionService(tokens, sessions, policy, clock), clock);
            return await handler.Handle(new(token), default);
        }
        async Task<T> RunAs<T>(Guid actor, Func<UserManagementService, Task<T>> action)
        {
            await using var db = new AppDbContext(options);
            return await action(new(db, clock, await TestAuthorization.ForUserAsync(db, clock, actor)));
        }
        Task<T> Run<T>(Func<UserManagementService, Task<T>> action) => RunAs(adminId, action);
        Task<ManagedUserDto> Change(Guid actor, Guid target, string act, string reason = "policy",
            string? key = null) => RunAs(actor, s => s.SetStatusAsync(actor, target,
            new UserStatusActionRequest { Action = act, Reason = reason }, key, default));
        Task<ManagedUserDto> ChangeAccount(Guid actor, Guid target, Guid account, string act,
            string reason = "policy", string? key = null) => RunAs(actor, s => s.SetAccountStatusAsync(
            actor, target, account, new AccountStatusActionRequest { Action = act, Reason = reason },
            key, default));
        async Task Expect(string code, Func<Task> action) =>
            Assert.Equal(code, (await Assert.ThrowsAsync<AuthException>(action)).Code);
        async Task ExpectLogin(string code)
        {
            var result = await LoginDriver();
            Assert.False(result.IsSuccess);
            Assert.Equal(code, result.ErrorCode);
        }
        try
        {
            await using (var db = new AppDbContext(options))
            {
                await ServiceSchema.InitializeAsync(db);
                await new DataSeeder(db, new BcryptPasswordService()).SeedAsync();
                driverId = (await db.Users.SingleAsync()).Id!.Value;
                var driverAccountId = await db.Accounts.Where(a => a.UserId == driverId)
                    .Select(a => a.Id).SingleAsync();
                ownerAccountId = Guid.NewGuid();
                var ownerTenantId = Guid.NewGuid();
                var tenantCode = "TEST-" + ownerTenantId.ToString("N");
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO tenants(id,code,name,contact_email,contact_phone)
                    VALUES ({ownerTenantId},{tenantCode},'Management fixture','tenant@example.test','0900000000')
                    """);
                if (!await db.Roles.AnyAsync(r => r.Code == "BUSINESS_OWNER"))
                    db.Roles.Add(new Role { Code = "BUSINESS_OWNER", Name = "Owner" });
                if (!await db.Roles.AnyAsync(r => r.Code == "PLATFORM_ADMIN"))
                    db.Roles.Add(new Role { Code = "PLATFORM_ADMIN", Name = "Admin" });
                db.Users.AddRange(
                    new User { Id = adminId, FullName = "Admin", Status = UserStatus.Active,
                        Accounts = [new Account { Id = Guid.NewGuid(), RoleCode = "PLATFORM_ADMIN" }] },
                    new User { Id = admin2Id, FullName = "Admin Two", Status = UserStatus.Active,
                        Accounts = [new Account { Id = Guid.NewGuid(), RoleCode = "PLATFORM_ADMIN" }] },
                    new User { Id = pendingId, FullName = "Pending", Status = UserStatus.PendingApproval },
                    new User { Id = deletedId, FullName = "Deleted", Status = UserStatus.Active, DeletedOn = clock.Now });
                db.Accounts.Add(new Account { Id = ownerAccountId, UserId = driverId,
                    RoleCode = "BUSINESS_OWNER", TenantId = ownerTenantId, Status = "ACTIVE",
                    CreatedOn = clock.Now });
                db.AuthSessions.AddRange(
                    new AuthSession { Id = Guid.NewGuid(), UserId = driverId, AccountId = driverAccountId,
                        AccessTokenId = tokenId, TokenHash = AuthSessionService.HashRefreshToken("test-refresh"),
                        CreatedAt = clock.Now, LastRefreshedAt = clock.Now, AccessExpiresAt = clock.Now.AddHours(1), ExpiresAt = clock.Now.AddDays(7) },
                    new AuthSession { Id = Guid.NewGuid(), UserId = driverId, AccountId = ownerAccountId,
                        AccessTokenId = ownerTokenId, TokenHash = AuthSessionService.HashRefreshToken("refresh-owner"),
                        CreatedAt = clock.Now, LastRefreshedAt = clock.Now, AccessExpiresAt = clock.Now.AddHours(1), ExpiresAt = clock.Now.AddDays(7) });
                await db.SaveChangesAsync();
            }
            await Expect("FORBIDDEN", () => RunAs(driverId, s => s.ListAsync(driverId, new(), default)));
            await Expect("FORBIDDEN", () => Change(driverId, driverId, "LOCK_USER"));
            await Expect("VALIDATION_FAILED", () => Run(s => s.ListAsync(adminId, new() { PageSize = 101 }, default)));
            await Expect("VALIDATION_FAILED", () => Change(adminId, driverId, "LOCK_USER", "   "));
            await Expect("VALIDATION_FAILED", () => Run(s => s.SetStatusAsync(adminId, driverId,
                new UserStatusActionRequest { Action = "LOCK_USER", Reason = "policy", IdempotencyKey = "key-b" },
                "key-a", default)));
            var page = await Run(s => s.ListAsync(adminId, new() { Role = "driver", Search = " DRIVER@GMAIL.COM " }, default));
            Assert.Equal(driverId, Assert.Single(page.Items).Id);
            Assert.Equal(1, page.Total);
            Assert.Empty((await Run(s => s.ListAsync(adminId, new() { Role = "operator" }, default))).Items);
            Assert.Equal(pendingId, Assert.Single((await Run(s => s.ListAsync(adminId, new() { Status = "pendingApproval" }, default))).Items).Id);
            Assert.Equal(4, (await Run(s => s.ListAsync(adminId, new(), default))).Total);
            Assert.Empty((await Run(s => s.ListAsync(adminId, new() { Page = int.MaxValue, PageSize = 100 }, default))).Items);
            var first = await Run(s => s.ListAsync(adminId, new() { PageSize = 1 }, default));
            var second = await Run(s => s.ListAsync(adminId, new() { PageSize = 1, Page = 2 }, default));
            Assert.NotEqual(first.Items.Single().Id, second.Items.Single().Id);
            var directory = await Run(s => s.GetAsync(adminId, driverId, default));
            Assert.False(directory.User.IsProtectedAdmin);
            Assert.Equal(2, directory.User.Accounts.Count);
            Assert.Contains(directory.User.Accounts, a => a.RoleCode == "DRIVER" && a.Role == "driver");
            Assert.Contains(directory.User.Accounts, a => a.RoleCode == "BUSINESS_OWNER" && a.Role == "owner");
            Assert.True((await Run(s => s.GetAsync(adminId, adminId, default))).User.IsProtectedAdmin);
            await Expect("USER_NOT_FOUND", () => Run(s => s.GetAsync(adminId, deletedId, default)));
            await Expect("USER_NOT_FOUND", () => Change(adminId, Guid.NewGuid(), "LOCK_USER"));
            await Expect("ACCOUNT_NOT_FOUND", () => ChangeAccount(adminId, driverId, Guid.NewGuid(), "DISABLE_ACCOUNT"));
            await Expect("ADMIN_ACCOUNT_PROTECTED", () => Change(adminId, adminId, "LOCK_USER"));
            await Expect("ADMIN_ACCOUNT_PROTECTED", () => Change(adminId, admin2Id, "DISABLE_USER"));
            await Expect("ADMIN_ACCOUNT_PROTECTED", () => ChangeAccount(adminId, admin2Id,
                Guid.NewGuid(), "DISABLE_ACCOUNT"));
            await Expect("INVALID_STATUS_TRANSITION", () => Change(adminId, pendingId, "LOCK_USER"));
            await Expect("INVALID_STATUS_TRANSITION", () => Change(adminId, pendingId, "DISABLE_USER"));
            var initialActivity = (await Run(s => s.GetAsync(adminId, driverId, default))).LoginActivity;
            Assert.Equal(2, initialActivity.Count);
            Assert.All(initialActivity, a => Assert.False(a.IsRevoked));
            Assert.All(initialActivity, a => Assert.NotNull(a.AccountId));

            var locked = await Change(adminId, driverId, "LOCK_USER", "abuse", "idem-lock");
            Assert.Equal("locked", locked.Status);
            Assert.True(locked.IsAdminLocked);
            Assert.Null(locked.LockedUntil);
            await ExpectLogin("ACCOUNT_LOCKED");
            var wrongPassword = await LoginDriver("Wrong@123");
            Assert.False(wrongPassword.IsSuccess);
            Assert.Equal("AUTH_FAILED", wrongPassword.ErrorCode);
            await Expect("INVALID_TOKEN", () => RefreshToken("test-refresh"));
            var lockedActivity = (await Run(s => s.GetAsync(adminId, driverId, default))).LoginActivity;
            Assert.Equal(2, lockedActivity.Count);
            Assert.All(lockedActivity, a => Assert.True(a.IsRevoked));
            Assert.Equal("locked", (await Change(adminId, driverId, "LOCK_USER", "abuse", "idem-lock")).Status);
            await Expect("IDEMPOTENCY_CONFLICT", () => Change(adminId, driverId, "DISABLE_USER", "abuse", "idem-lock"));

            var disabled = await Change(adminId, driverId, "DISABLE_USER", "fraud");
            Assert.True(disabled.IsAdminLocked);
            Assert.True(disabled.IsAdminDisabled);
            await ExpectLogin("USER_DISABLED");
            var unlocked = await Change(adminId, driverId, "UNLOCK_USER", "reviewed");
            Assert.False(unlocked.IsAdminLocked);
            Assert.True(unlocked.IsAdminDisabled);
            await ExpectLogin("USER_DISABLED");
            var enabled = await Change(adminId, driverId, "RE_ENABLE_USER", "cleared");
            Assert.False(enabled.IsAdminDisabled);
            Assert.True((await LoginDriver()).IsSuccess);

            await Change(adminId, driverId, "LOCK_USER");
            await Change(adminId, driverId, "DISABLE_USER");
            var reEnabledWhileLocked = await Change(adminId, driverId, "RE_ENABLE_USER");
            Assert.True(reEnabledWhileLocked.IsAdminLocked);
            Assert.False(reEnabledWhileLocked.IsAdminDisabled);
            await ExpectLogin("ACCOUNT_LOCKED");

            var timedLock = clock.Now.AddMinutes(15);
            await using (var db = new AppDbContext(options))
            {
                var user = await db.Users.SingleAsync(u => u.Id == driverId);
                user.LockedUntil = timedLock;
                await db.SaveChangesAsync();
            }
            var afterUnlock = await Change(adminId, driverId, "UNLOCK_USER");
            Assert.False(afterUnlock.IsAdminLocked);
            Assert.Equal(timedLock, afterUnlock.LockedUntil);
            await ExpectLogin("ACCOUNT_LOCKED");
            await using (var db = new AppDbContext(options))
            {
                var user = await db.Users.SingleAsync(u => u.Id == driverId);
                user.LockedUntil = null;
                await db.SaveChangesAsync();
            }

            var token2 = Guid.NewGuid(); var token3 = Guid.NewGuid();
            await using (var db = new AppDbContext(options))
            {
                var driverAccount = await db.Accounts.Where(a => a.UserId == driverId && a.RoleCode == "DRIVER")
                    .Select(a => a.Id).SingleAsync();
                db.AuthSessions.AddRange(
                    new AuthSession { Id = Guid.NewGuid(), UserId = driverId, AccountId = driverAccount,
                        AccessTokenId = token2, TokenHash = AuthSessionService.HashRefreshToken("refresh-2"),
                        CreatedAt = clock.Now, LastRefreshedAt = clock.Now, AccessExpiresAt = clock.Now.AddHours(1), ExpiresAt = clock.Now.AddDays(7) },
                    new AuthSession { Id = Guid.NewGuid(), UserId = driverId, AccountId = ownerAccountId,
                        AccessTokenId = token3, TokenHash = AuthSessionService.HashRefreshToken("refresh-3"),
                        CreatedAt = clock.Now, LastRefreshedAt = clock.Now, AccessExpiresAt = clock.Now.AddHours(1), ExpiresAt = clock.Now.AddDays(7) });
                await db.SaveChangesAsync();
            }
            var accountDisabled = await ChangeAccount(adminId, driverId, ownerAccountId, "DISABLE_ACCOUNT", "policy", "idem-account");
            Assert.Contains(accountDisabled.Accounts, a => a.Id == ownerAccountId && a.IsAdminDisabled);
            await using (var db = new AppDbContext(options))
            {
                var sessions = new PostgresAuthSessionStore(db, clock);
                Assert.True(await sessions.IsActiveAsync(token2, driverId, default));
                Assert.False(await sessions.IsActiveAsync(token3, driverId, default));
            }
            Assert.NotNull(await RefreshToken("refresh-2"));
            await Expect("INVALID_TOKEN", () => RefreshToken("refresh-3"));
            await Expect("INVALID_STATUS_TRANSITION", () => ChangeAccount(adminId, driverId, ownerAccountId, "DISABLE_ACCOUNT"));
            Assert.False((await ChangeAccount(adminId, driverId, ownerAccountId, "RE_ENABLE_ACCOUNT")).Accounts
                .Single(a => a.Id == ownerAccountId).IsAdminDisabled);

            var ownerTokenAgain = Guid.NewGuid();
            await using (var db = new AppDbContext(options))
            {
                db.AuthSessions.Add(new AuthSession { Id = Guid.NewGuid(), UserId = driverId,
                    AccountId = ownerAccountId, AccessTokenId = ownerTokenAgain,
                    TokenHash = AuthSessionService.HashRefreshToken("refresh-4"), CreatedAt = clock.Now,
                    LastRefreshedAt = clock.Now, AccessExpiresAt = clock.Now.AddHours(1), ExpiresAt = clock.Now.AddDays(7) });
                await db.SaveChangesAsync();
            }
            await Change(adminId, driverId, "LOCK_USER");
            await using (var db = new AppDbContext(options))
            {
                var sessions = new PostgresAuthSessionStore(db, clock);
                Assert.False(await sessions.IsActiveAsync(token2, driverId, default));
                Assert.False(await sessions.IsActiveAsync(ownerTokenAgain, driverId, default));
                Assert.Equal(1, await db.UserAccessAuditEvents.CountAsync(e => e.IdempotencyKey == "idem-lock"));
                var audit = await db.UserAccessAuditEvents.SingleAsync(e => e.Action == "DISABLE_ACCOUNT");
                Assert.Equal("ACCOUNT", audit.Scope); Assert.Equal(ownerAccountId, audit.TargetAccountId);
                Assert.Equal("policy", audit.Reason); Assert.True(audit.RevokedSessionCount >= 1);
                foreach (var row in await db.UserAccessAuditEvents.ToListAsync())
                    foreach (var json in new[] { row.PriorStateJson, row.ResultingStateJson })
                    {
                        Assert.DoesNotContain("password", json, StringComparison.OrdinalIgnoreCase);
                        Assert.DoesNotContain("token", json, StringComparison.OrdinalIgnoreCase);
                        Assert.DoesNotContain("secret", json, StringComparison.OrdinalIgnoreCase);
                    }
            }
            Assert.Equal(driverId, Assert.Single((await Run(s => s.ListAsync(adminId, new() { Status = "locked" }, default))).Items).Id);
            await Expect("IDEMPOTENCY_CONFLICT", () => Change(adminId, driverId, "UNLOCK_USER", "policy", "idem-lock"));

            await using (var db = new AppDbContext(options))
                await db.Users.Where(u => u.Id == adminId).ExecuteUpdateAsync(
                    s => s.SetProperty(u => u.Status, UserStatus.Locked));
            await Expect("FORBIDDEN", () => Change(adminId, driverId, "RE_ENABLE_USER"));
        }
        finally
        {
            Assert.Matches("^smartpark_auth_test_[0-9a-f]{32}$", database);
            await new NpgsqlCommand($"DROP DATABASE \"{database}\" WITH (FORCE)", connection).ExecuteNonQueryAsync();
        }
    }
}