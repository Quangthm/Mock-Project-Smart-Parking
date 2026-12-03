namespace SmartParking.FacilityService.Application.Common.Security;

public interface IOwnerScopeReader
{
    Task<IdentityScope> ScopeAsync(CancellationToken ct);
}
