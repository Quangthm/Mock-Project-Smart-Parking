namespace SmartParking.FacilityService.Application.Availability;

/// <summary>
/// Binding object echoed verbatim between Facility request and Operations .3b response.
/// </summary>
public sealed record ResourceAvailabilityBinding(
    Guid TenantId,
    Guid SiteId,
    Guid ConfigurationVersion,
    string ModelAssetRevision,
    string RegisteredMappingRevision,
    string Category,
    ResourceAvailabilityEvaluation Evaluation);
