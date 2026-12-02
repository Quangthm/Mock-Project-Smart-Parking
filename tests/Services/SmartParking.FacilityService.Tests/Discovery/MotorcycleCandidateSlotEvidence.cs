namespace SmartParking.FacilityService.Tests.Discovery;

/// <summary>
/// Isolated .2b per-slot structural evidence shape (F-R01): no certificates or occupancy fields.
/// </summary>
internal sealed record MotorcycleCandidateSlotEvidence(
    Guid SlotId,
    bool? Eligible,
    bool? FixedBackup);
