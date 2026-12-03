namespace SmartParking.FacilityService.Application.Availability;

/// <summary>
/// Issues short-lived RS256 service tokens for <c>FacilityDiscoveryService</c>.
/// </summary>
public interface IFacilityDiscoveryTokenSigner
{
    string CreateToken(Guid tenantId, Guid siteId, DateTimeOffset? issuedAt = null);
}
