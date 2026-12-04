namespace UserService.Application.Usecase.IdentityAccess;

public sealed record OwnerScope(Guid UserId, Guid[] TenantIds);