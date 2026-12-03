namespace SmartParking.FacilityService.Application.Common.Security;

public sealed record IdentityScope(Guid UserId, Guid[] TenantIds);