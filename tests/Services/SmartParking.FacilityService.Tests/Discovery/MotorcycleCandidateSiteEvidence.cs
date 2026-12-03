namespace SmartParking.FacilityService.Tests.Discovery;

/// <summary>
/// Isolated .2b site structural evidence reusing <c>RegisteredMembershipComplete</c> (M01) without extra wire fields.
/// </summary>
internal sealed record MotorcycleCandidateSiteEvidence(
    Guid SiteId,
    Guid TenantId,
    Guid ConfigurationVersion,
    bool RegisteredMembershipComplete,
    IReadOnlyList<MotorcycleCandidateSlotEvidence> Slots);
