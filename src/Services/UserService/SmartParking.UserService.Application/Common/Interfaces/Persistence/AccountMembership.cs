namespace UserService.Application.Common.Interfaces.Persistence;

public sealed record AccountMembership(Guid AccountId, Guid UserId, string RoleCode, string Status,
    DateTimeOffset? DeletedAt, Guid? TenantId, Guid? SiteId, bool HasOperatorGrant,
    DateTimeOffset? AdminDisabledAt);