using System.Reflection;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SmartParking.UserService.Domain.Entities;
using UserService.Application.Authorization;
using UserService.Application.Common.Interfaces.Persistence;
using UserService.Application.Common.Interfaces.Services;
using UserService.Application.Common.Models.Exceptions;

namespace SmartParking.UserService.Tests;

public sealed class PublicationEvidenceTests
{
    [Theory]
    [InlineData(SmartParking.UserService.Domain.Enum.UserStatus.PendingApproval, "PENDING_APPROVAL")]
    [InlineData(SmartParking.UserService.Domain.Enum.UserStatus.Inactive, "ACTIVE")]
    [InlineData(SmartParking.UserService.Domain.Enum.UserStatus.Active, "INACTIVE")]
    public void AdditionalSiteOwnerScopeRequiresAnActiveOwnerAndAccount(
        SmartParking.UserService.Domain.Enum.UserStatus status, string accountStatus)
    {
        var fixture = new AuthTestFixture();
        var user = fixture.User;
        var account = user.Accounts.Single();
        user.Status = status;
        account.Status = accountStatus;
        account.RoleCode = "BUSINESS_OWNER";
        var session = new AuthSession { Id = Guid.NewGuid(), AccessTokenId = Guid.NewGuid(), UserId = user.Id!.Value,
            AccountId = account.Id, AccessExpiresAt = fixture.Clock.Now.AddHours(1), ExpiresAt = fixture.Clock.Now.AddDays(1) };
        var actor = new TestCurrentActor(user.Id, "owner", account.Id, session.AccessTokenId);
        var state = new CurrentAccessState(user, account, session, account.RoleCode);
        var error = Assert.Throws<AuthException>(() => CurrentAccessPolicy.RequireCurrentAccess(state, actor, fixture.Clock));
        Assert.Equal(403, error.StatusCode);
    }

    [Theory]
    [InlineData("pending")]
    [InlineData("rejected")]
    public async Task AdditionalSiteEvidenceRequiresApprovedApplicationBeforeFacilityRead(string status)
    {
        var actor = Guid.NewGuid();
        var tenant = Guid.NewGuid();
        var store = DispatchProxy.Create<IIdentityWorkflowStore, Store>();
        ((Store)store).Decision = new OwnerApplication { Id = tenant, UserId = actor, Status = status, LotType = "outdoor",
            ReviewedAt = DateTimeOffset.UtcNow, ReviewedBy = Guid.NewGuid(), LotSetupJson = "{}" };
        var auth = DispatchProxy.Create<IAccountAuthorizationService, Authorization>();
        ((Authorization)auth).Scope = new(actor, [tenant]);
        var site = Guid.NewGuid();
        var directory = new TestParkingDirectory();
        directory.AdditionalSite = new(site, tenant, "outdoor");
        var handler = new PublicationEvidenceHandler(auth, store, directory);
        var rejection = await Assert.ThrowsAsync<AuthException>(() => handler.Handle(new(site), default));
        Assert.Equal("RESOURCE_NOT_FOUND", rejection.Code);
        Assert.Empty(directory.AdditionalSiteReads);
    }

    [Fact]
    public async Task ActualMediatorRequiresFinalApprovalAndExactOwnedInitialLot()
    {
        var actor=Guid.NewGuid(); var site=Guid.NewGuid();
        var store=DispatchProxy.Create<IIdentityWorkflowStore, Store>();
        var fake=(Store)store;
        fake.Decision = new OwnerApplication { Id=site, UserId=actor, Status="pending", LotType="multi-storey",
            LotSetupJson="{}", ReviewedAt=DateTimeOffset.UtcNow, ReviewedBy=Guid.NewGuid() };
        var auth=DispatchProxy.Create<IAccountAuthorizationService, Authorization>();
        ((Authorization)auth).Scope = new(actor, [site]);
        var services=new ServiceCollection();
        services.AddLogging();
        services.AddMediatR(c => c.RegisterServicesFromAssemblyContaining<PublicationEvidenceHandler>());
        var directory = new TestParkingDirectory();
        services.AddSingleton(store); services.AddSingleton(auth); services.AddSingleton<IParkingDirectory>(directory);
        await using var provider=services.BuildServiceProvider();
        var mediator=provider.GetRequiredService<IMediator>();
        Assert.Equal("RESOURCE_NOT_FOUND",(await Assert.ThrowsAsync<AuthException>(() => mediator.Send(new PublicationEvidenceQuery(site)))).Code);
        fake.Decision.Status="approved";
        Assert.Equal("multi_storey",(await mediator.Send(new PublicationEvidenceQuery(site))).LotType);
        await Assert.ThrowsAsync<AuthException>(() => mediator.Send(new PublicationEvidenceQuery(Guid.NewGuid())));
        var additional = Guid.NewGuid();
        directory.AdditionalSite = new(additional, site, "outdoor");
        var evidence = await mediator.Send(new PublicationEvidenceQuery(additional));
        Assert.Equal((additional, site, actor, fake.Decision.ReviewedAt!.Value), directory.AdditionalSiteReads.Last());
        Assert.Equal(new PublicationEvidence(additional, site, "outdoor", actor, fake.Decision.ReviewedAt), evidence);
        directory.AdditionalSite = new(additional, Guid.NewGuid(), "outdoor");
        await Assert.ThrowsAsync<AuthException>(() => mediator.Send(new PublicationEvidenceQuery(additional)));
        fake.Decision.UserId=Guid.NewGuid();
        await Assert.ThrowsAsync<AuthException>(() => mediator.Send(new PublicationEvidenceQuery(site)));
        fake.Decision.UserId=actor; fake.Decision.ReviewedAt=null;
        await Assert.ThrowsAsync<AuthException>(() => mediator.Send(new PublicationEvidenceQuery(site)));
    }
    public class Store : DispatchProxy
    {
        public OwnerApplication Decision = null!;
        protected override object? Invoke(MethodInfo? method, object?[]? args) => method!.Name switch
        {
            "FindOwnerApplicationByUserAsync" => Task.FromResult<OwnerApplication?>(Decision),
            _ => throw new NotSupportedException(method.Name)
        };
    }
    public class Authorization : DispatchProxy
    {
        public IdentityScope Scope=null!;
        protected override object? Invoke(MethodInfo? method, object?[]? args) => method!.Name switch
        {
            "OwnerScopeAsync" => Task.FromResult(Scope),
            _ => throw new NotSupportedException(method.Name)
        };
    }
}
