namespace SmartParking.FacilityService.Application.Discovery;

public sealed record DiscoverySiteRequest(Guid SiteId, Guid ConfigurationVersion = default);
