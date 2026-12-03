namespace SmartParking.FacilityService.Tests.Discovery;

internal sealed record MotorcycleSiteFixture(
    Guid SiteId,
    Guid TenantId,
    Guid ConfigurationVersion,
    IReadOnlyList<string> PublishedCategories,
    IReadOnlyDictionary<string, int> PooledCapacities,
    bool OwnerCertifiedNoMotorcyclePool,
    IReadOnlyList<MotorcycleSlotFixtureRecord> Slots);
