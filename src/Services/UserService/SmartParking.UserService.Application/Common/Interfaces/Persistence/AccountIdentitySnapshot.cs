namespace UserService.Application.Common.Interfaces.Persistence;

public sealed record AccountIdentitySnapshot(
    Guid AccountId,
    Guid UserId,
    string FullName,
    string RoleCode,
    string AccountStatus);
