namespace SmartParking.FacilityService.Application.Availability;

/// <summary>
/// Canonical slot-to-mesh mapping entry included in <see cref="ModelMappingIdentityInput"/>.
/// </summary>
public sealed record RegisteredSlotMappingEntry(
    Guid SlotId,
    string SlotCode,
    string? MeshBinding);
