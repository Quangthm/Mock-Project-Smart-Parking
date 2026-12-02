namespace SmartParking.FacilityService.Application.Availability;

/// <summary>
/// Resolves deterministic, immutable <c>modelAssetRevision</c> and <c>registeredMappingRevision</c> values.
/// </summary>
public interface IModelMappingIdentityResolver
{
    ModelMappingIdentity? Resolve(ModelMappingIdentityInput input);
}
