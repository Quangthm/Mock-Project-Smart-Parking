namespace UserService.Application.Usecase.IdentityAccess.Queries;

public sealed record AccountIdentityDto(
    Guid AccountId,
    Guid UserId,
    string FullName,
    string RoleCode,
    string AccountStatus);
