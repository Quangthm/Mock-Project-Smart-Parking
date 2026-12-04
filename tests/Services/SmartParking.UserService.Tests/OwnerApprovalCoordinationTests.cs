using System.Reflection;
using System.Text.Json;
using SmartParking.UserService.Domain.Entities;
using SmartParking.UserService.Domain.Enum;
using UserService.Application.Common.Interfaces.Persistence;
using UserService.Application.Common.Interfaces.Services;
using UserService.Application.Common.Models.Exceptions;
using UserService.Application.DTOs;
using UserService.Application.Services;
using UserService.Infrastructure.Services;

namespace SmartParking.UserService.Tests;

public sealed class OwnerApprovalCoordinationTests
{
    [Fact]
    public async Task RemoteProvisioningOccursOutsideTransactionAndCompletedReplayDoesNotRepeatIt()
    {
        var f = new Fixture();
        var first = await f.Approve();
        var replay = await f.Approve();
        Assert.Equal("approved", first.Status);
        Assert.Equal(first.Id, replay.Id);
        Assert.Equal(first.DeliveryId, replay.DeliveryId);
        Assert.Equal(1, f.RemoteCalls);
        Assert.Single(f.Store.Deliveries);
        Assert.False(f.Store.InTransaction);
        Assert.True(f.Store.TenantExists);
    }

    [Fact]
    public async Task LostRemoteResponseKeepsIntentAndRetryUsesSameOperation()
    {
        var f = new Fixture { LoseResponse = true };
        await Assert.ThrowsAsync<HttpRequestException>(() => f.Approve());
        Assert.Equal("pending", f.Store.Application.Status);
        Assert.NotNull(f.Store.Application.ApprovalRequestedBy);
        Assert.Empty(f.Store.Deliveries);
        Assert.False(f.Store.InTransaction);
        f.LoseResponse = false;
        Assert.Equal("approved", (await f.Approve()).Status);
        Assert.Equal(2, f.RemoteCalls);
        Assert.Single(f.OperationIds.Distinct());
        Assert.Single(f.Store.Deliveries);
    }

    [Fact]
    public async Task FailedLocalFinalizeCanRetryWithoutLosingDurableIntent()
    {
        var f = new Fixture();
        f.Store.FailFinalizeCommit = true;
        await Assert.ThrowsAsync<IOException>(() => f.Approve());
        Assert.Equal("pending", f.Store.Application.Status);
        Assert.NotNull(f.Store.Application.ApprovalRequestedBy);
        Assert.Empty(f.Store.Deliveries);
        Assert.False(f.Store.TenantExists);
        f.Store.FailFinalizeCommit = false;
        Assert.Equal("approved", (await f.Approve()).Status);
        Assert.True(f.Store.TenantExists);
        Assert.Single(f.OperationIds.Distinct());
        Assert.Single(f.Store.Deliveries);
    }

    [Fact]
    public async Task RevokedAdminCannotReadCompletedReplay()
    {
        var f = new Fixture();
        await f.Approve();
        f.Store.AdminAllowed = false;
        var error = await Assert.ThrowsAsync<AuthException>(() => f.Approve());
        Assert.Equal("FORBIDDEN", error.Code);
        Assert.Equal(1, f.RemoteCalls);
    }

    private sealed class Fixture : IParkingDirectory
    {
        public Task<DirectorySite?> ReadAdditionalSiteAsync(Guid siteId, Guid tenantId, Guid ownerId, DateTimeOffset reviewedAt, CancellationToken ct) =>
            Task.FromResult<DirectorySite?>(null);
        public readonly StoreProxy Store;
        private readonly OwnerRegistrationService service;
        private readonly Guid admin = Guid.NewGuid();
        public bool LoseResponse;
        public int RemoteCalls;
        public readonly List<Guid> OperationIds = [];
        public Fixture()
        {
            var port = DispatchProxy.Create<IIdentityWorkflowStore, StoreProxy>();
            Store = (StoreProxy)(object)port;
            var passwords = new BcryptPasswordService();
            var identity = new AuthTestFixture();
            identity.User.Id = admin;
            var account = identity.User.Accounts.Single();
            account.UserId = admin;
            account.RoleCode = "PLATFORM_ADMIN";
            identity.Auth.CreateAsync(identity.User, default).GetAwaiter().GetResult();
            var session = identity.Sessions.Snapshot.Single();
            var authorization = new global::UserService.Application.Authorization.AccountAuthorizationService(
                TestAccess.Service(identity, new TestCurrentActor(admin, "admin", account.Id, session.AccessTokenId), identity.Clock),
                UnsupportedFeature.Create<IAuthorizationScopeStore>(), this,
                Microsoft.Extensions.Logging.Abstractions.NullLogger<global::UserService.Application.Authorization.AccountAuthorizationService>.Instance);
            var workflows = new AccountWorkflowService(port, passwords, new TestWorkflowProtector(), TimeProvider.System, authorization);
            service = new(port, passwords, TimeProvider.System, this, workflows, authorization);
        }
        public Task<OwnerApplicationDto> Approve() => service.ReviewAsync(admin, Store.Application.Id, new() { Status = "approved" }, default);
        public Task ProvisionOwnerSiteAsync(Guid applicationId, Guid tenantId, string name, string email, string phone, OwnerLotSetupDto lot, CancellationToken ct)
        {
            Assert.False(Store.InTransaction);
            Assert.NotNull(Store.Application.ApprovalRequestedBy);
            Assert.Equal(Store.Application.Id, applicationId);
            Assert.Equal(applicationId, tenantId);
            RemoteCalls++;
            OperationIds.Add(applicationId);
            return LoseResponse ? Task.FromException(new HttpRequestException("response lost")) : Task.CompletedTask;
        }
        public Task ProvisionTenantAsync(Guid id, string name, string email, string phone, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<DirectorySite>> ActiveSitesAsync(Guid[] sites, Guid[] tenants, CancellationToken ct) => throw new NotSupportedException();
    }

}
