namespace UserService.Application.Common.Interfaces.Services;

public sealed record IdentityScope(Guid UserId, Guid[] TenantIds);