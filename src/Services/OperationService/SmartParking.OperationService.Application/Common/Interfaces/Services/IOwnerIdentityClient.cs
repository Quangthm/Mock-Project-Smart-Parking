namespace SmartParking.OperationService.Application.Common.Interfaces.Services;

public interface IOwnerIdentityClient
{
    Task<OwnerIdentityScope> GetOwnerScopeAsync(CancellationToken ct = default);
}
