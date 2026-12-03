using UserService.Application.Authorization;
using SmartParking.UserService.Domain.Entities;

namespace UserService.Application.Common.Interfaces.Services;

public interface IAccountAuthorizationService
{
    Task<CurrentAccessContext> RequireAdminAsync(Guid userId, bool lockRows, CancellationToken ct);
    Task<CurrentAccessContext> RequireOwnerReviewAsync(Guid userId, bool lockRows, CancellationToken ct);
    Task<IdentityScope> RequireOwnerManagementAsync(Guid userId, bool lockRows, CancellationToken ct);
    Task<IReadOnlyList<DirectorySite>> RequireManagedSitesAsync(Guid userId, Guid[] siteIds, CancellationToken ct);
    Task<IdentityScope> OwnerScopeAsync(CancellationToken ct);
    Task<IReadOnlyList<OperatorAssignment>> OperatorAssignmentsAsync(Guid userId, CancellationToken ct);
    Task<IdentityScope> OperatorScopeAsync(Guid siteId, CancellationToken ct);
    Task<Guid[]> DriverAccountsAsync(Guid userId, CancellationToken ct);
    Task<CurrentAccessContext> RequireDriverAsync(Guid userId, bool lockRows, CancellationToken ct);
    Task<CurrentAccessContext> RequireOwnSecurityAsync(Guid userId, CancellationToken ct);
    Task RequireDeliveryAsync(Guid userId, WorkflowDelivery delivery, CancellationToken ct);
}