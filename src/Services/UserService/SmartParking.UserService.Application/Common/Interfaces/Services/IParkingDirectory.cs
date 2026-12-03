namespace UserService.Application.Common.Interfaces.Services;

// Transport contract only. UserService never reads FacilityService persistence.
public sealed record DirectorySite(Guid Id, Guid TenantId, string? AdditionalSiteLotType = null);
public interface IParkingDirectory
{
    Task<DirectorySite?> ReadAdditionalSiteAsync(Guid siteId, Guid tenantId, Guid ownerId, DateTimeOffset reviewedAt, CancellationToken ct);
    Task ProvisionOwnerSiteAsync(Guid applicationId, Guid tenantId, string name, string email, string phone, UserService.Application.DTOs.OwnerLotSetupDto lot, CancellationToken ct);
    Task ProvisionTenantAsync(Guid tenantId, string name, string email, string phone, CancellationToken ct);
    Task<IReadOnlyList<DirectorySite>> ActiveSitesAsync(Guid[] siteIds, Guid[] tenantIds, CancellationToken ct);
}
