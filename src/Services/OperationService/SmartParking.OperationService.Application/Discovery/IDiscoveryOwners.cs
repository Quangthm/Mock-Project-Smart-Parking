namespace SmartParking.OperationService.Application.Discovery;

public interface IDiscoveryOwners
{
    Task<DiscoveryCapacityScope> ReadScanStructureAsync(Guid tenantId, Guid siteId, CancellationToken ct);
    Task<CandidateBatch> Candidates(DiscoverySite[] sites, SearchFilter filter, DateTimeOffset at, CancellationToken ct);
    Task<FacilityPage> Sites(SearchFilter filter, string? cursor, CancellationToken ct);
    Task<PriceBatch> Prices(PricingSiteScope[] sites, SearchFilter filter, DateTimeOffset at, CancellationToken ct);
}
