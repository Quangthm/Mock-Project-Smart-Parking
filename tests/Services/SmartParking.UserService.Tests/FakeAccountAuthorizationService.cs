using SmartParking.UserService.Domain.Entities;
using UserService.Application.Authorization;
using UserService.Application.Common.Interfaces.Services;

namespace SmartParking.UserService.Tests;

internal sealed class FakeAccountAuthorizationService(User adminUser, Account adminAccount)
    : IAccountAuthorizationService
{
    public Task<CurrentAccessContext> RequireAdminAsync(Guid userId, bool lockRows, CancellationToken ct) =>
        Task.FromResult(new CurrentAccessContext(adminUser, adminAccount, new AuthSession(),
            adminAccount.RoleCode, "admin"));

    public Task<CurrentAccessContext> RequireOwnerReviewAsync(Guid userId, bool lockRows, CancellationToken ct) => throw new NotSupportedException();
    public Task<IdentityScope> RequireOwnerManagementAsync(Guid userId, bool lockRows, CancellationToken ct) => throw new NotSupportedException();
    public Task<IReadOnlyList<DirectorySite>> RequireManagedSitesAsync(Guid userId, Guid[] siteIds, CancellationToken ct) => throw new NotSupportedException();
    public Task<IdentityScope> OwnerScopeAsync(CancellationToken ct) => throw new NotSupportedException();
    public Task<IReadOnlyList<OperatorAssignment>> OperatorAssignmentsAsync(Guid userId, CancellationToken ct) => throw new NotSupportedException();
    public Task<IdentityScope> OperatorScopeAsync(Guid siteId, CancellationToken ct) => throw new NotSupportedException();
    public Task<Guid[]> DriverAccountsAsync(Guid userId, CancellationToken ct) => throw new NotSupportedException();
    public Task<CurrentAccessContext> RequireDriverAsync(Guid userId, bool lockRows, CancellationToken ct) => throw new NotSupportedException();
    public Task<CurrentAccessContext> RequireOwnSecurityAsync(Guid userId, CancellationToken ct) => throw new NotSupportedException();
    public Task RequireDeliveryAsync(Guid userId, WorkflowDelivery delivery, CancellationToken ct) => throw new NotSupportedException();
}