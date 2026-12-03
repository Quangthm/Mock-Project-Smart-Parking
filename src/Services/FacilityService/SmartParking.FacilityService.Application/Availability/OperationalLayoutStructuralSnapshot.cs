namespace SmartParking.FacilityService.Application.Availability;

/// <summary>
/// Structural evidence captured inside the Facility read transaction prior to closing it and calling .3b.
/// </summary>
public sealed record OperationalLayoutStructuralSnapshot(
    Guid TenantId,
    Guid SiteId,
    Guid? ConfigurationVersion,
    string? ModelFileName,
    string? LotType,
    DateTimeOffset StructuralObservedAt,
    bool RegisteredPointComplete,
    IReadOnlyList<RegisteredAvailabilityResource> RegisteredResources,
    bool VisibleComplete,
    IReadOnlyList<VisibleAvailabilityResource> VisibleResources,
    IReadOnlyList<RegisteredSlotMappingEntry> RegisteredMappings);
