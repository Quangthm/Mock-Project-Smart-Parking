namespace SmartParking.FacilityService.Application.Availability;

/// <summary>
/// Provides raw GLB bytes or an explicit build/manifest digest for computing <c>modelAssetRevision</c>.
/// </summary>
public interface IModelAssetContentSource
{
    byte[]? ReadAssetBytes(string normalizedModelFileName);

    string? TryGetManifestRevision(string normalizedModelFileName);
}
