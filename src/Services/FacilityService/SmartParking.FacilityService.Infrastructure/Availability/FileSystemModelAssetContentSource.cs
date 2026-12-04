using Microsoft.Extensions.Options;
using SmartParking.FacilityService.Application.Availability;

namespace SmartParking.FacilityService.Infrastructure.Availability;

/// <summary>
/// Reads immutable GLB asset bytes from configured local root or manifest entries without traversal.
/// </summary>
public sealed class FileSystemModelAssetContentSource(
    IOptions<FacilityResourceAvailabilityOptions> options) : IModelAssetContentSource
{
    public byte[]? ReadAssetBytes(string normalizedModelFileName)
    {
        if (!IsSafeFileName(normalizedModelFileName))
            return null;

        var root = options.Value.ModelAssetRootPath;
        if (string.IsNullOrWhiteSpace(root))
            return null;

        var fullRoot = Path.GetFullPath(root);
        var normalizedRoot = fullRoot.EndsWith(Path.DirectorySeparatorChar)
            ? fullRoot
            : fullRoot + Path.DirectorySeparatorChar;
        var candidate = Path.GetFullPath(Path.Combine(fullRoot, normalizedModelFileName));

        if (!candidate.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase))
            return null;

        return File.Exists(candidate) ? File.ReadAllBytes(candidate) : null;
    }

    public string? TryGetManifestRevision(string normalizedModelFileName)
    {
        if (!IsSafeFileName(normalizedModelFileName))
            return null;

        var manifest = options.Value.ModelAssetManifest;
        if (manifest is null || manifest.Count == 0)
            return null;

        foreach (var pair in manifest)
        {
            if (string.Equals(pair.Key.Trim(), normalizedModelFileName, StringComparison.OrdinalIgnoreCase))
                return string.IsNullOrWhiteSpace(pair.Value) ? null : pair.Value.Trim();
        }

        return null;
    }

    private static bool IsSafeFileName(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            return false;

        var trimmed = fileName.Trim();
        if (trimmed.Contains('/') || trimmed.Contains('\\') || trimmed.Contains("..", StringComparison.Ordinal))
            return false;

        return string.Equals(Path.GetFileName(trimmed), trimmed, StringComparison.Ordinal);
    }
}
