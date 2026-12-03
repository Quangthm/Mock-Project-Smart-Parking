namespace UserService.Application.DTOs;

public sealed record ManagedUserDto(Guid Id, string FullName, string? Email, string? Phone,
    string[] Roles, string Status, DateTimeOffset? CreatedAt, DateTimeOffset? LockedUntil,
    bool IsAdminLocked, DateTimeOffset? AdminLockedAt, string? AdminLockedReason,
    bool IsAdminDisabled, DateTimeOffset? AdminDisabledAt, string? AdminDisabledReason,
    bool IsProtectedAdmin, IReadOnlyList<ManagedAccountDto> Accounts);