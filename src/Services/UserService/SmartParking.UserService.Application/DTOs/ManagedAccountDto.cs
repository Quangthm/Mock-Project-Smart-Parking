namespace UserService.Application.DTOs;

public sealed record ManagedAccountDto(Guid Id, string Role, string RoleCode, string Status,
    Guid? TenantId, Guid? SiteId, bool IsAdminDisabled, DateTimeOffset? AdminDisabledAt,
    string? AdminDisabledReason, DateTimeOffset? CreatedAt);