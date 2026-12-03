namespace SmartParking.FacilityService.Application.Availability;

/// <summary>
/// Structural inputs used to derive immutable GLB asset and slot-mapping revisions.
/// </summary>
public sealed record ModelMappingIdentityInput(
    string? ModelFileName,
    Guid? ConfigurationVersion,
    IReadOnlyList<RegisteredSlotMappingEntry> RegisteredMappings);
