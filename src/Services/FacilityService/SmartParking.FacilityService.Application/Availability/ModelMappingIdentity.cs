namespace SmartParking.FacilityService.Application.Availability;

/// <summary>
/// Immutable model asset and registered mapping revisions required by the private .3b contract.
/// </summary>
public sealed record ModelMappingIdentity(
    string ModelAssetRevision,
    string RegisteredMappingRevision);
