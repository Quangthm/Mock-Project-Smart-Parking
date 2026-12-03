namespace SmartParking.OperationService.Application.Common.Interfaces.Services;

public sealed record OwnerIdentityScope(Guid UserId, IReadOnlyList<Guid> TenantIds);