namespace SmartParking.FacilityService.Application.Discovery;

public sealed record DiscoveryCandidateSite(
    Guid SiteId,
    Guid TenantId,
    Guid ConfigurationVersion,
    bool RegisteredMembershipComplete,
    IReadOnlyList<DiscoveryCandidateSlot> Slots);
