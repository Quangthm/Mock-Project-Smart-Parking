namespace SmartParking.FacilityService.Application.Discovery;

public sealed record DiscoveryCandidateSlot(
    Guid SlotId,
    bool? Eligible,
    bool? FixedBackup);
