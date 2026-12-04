using System.Security.Cryptography;
using System.Text;

namespace SmartParking.FacilityService.Application.Availability;

/// <summary>
/// Derives fail-closed immutable GLB content and canonical slot-mapping revisions (<= 128 UTF-16 chars).
/// </summary>
public sealed class ModelMappingIdentityResolver(IModelAssetContentSource contentSource)
    : IModelMappingIdentityResolver
{
    public const int MaxRevisionLength = 128;

    public ModelMappingIdentity? Resolve(ModelMappingIdentityInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var normalizedFileName = NormalizeModelFileName(input.ModelFileName);
        if (normalizedFileName is null)
            return null;

        var modelAssetRevision = ResolveModelAssetRevision(normalizedFileName);
        if (!IsValidRevision(modelAssetRevision))
            return null;

        var registeredMappingRevision = ResolveRegisteredMappingRevision(
            input.ConfigurationVersion,
            input.RegisteredMappings);
        if (!IsValidRevision(registeredMappingRevision))
            return null;

        return new ModelMappingIdentity(modelAssetRevision!, registeredMappingRevision!);
    }

    private string? ResolveModelAssetRevision(string normalizedFileName)
    {
        var bytes = contentSource.ReadAssetBytes(normalizedFileName);
        if (bytes is { Length: > 0 })
        {
            var hash = SHA256.HashData(bytes);
            return $"glb:sha256:{Convert.ToHexStringLower(hash)}";
        }

        var manifestRevision = contentSource.TryGetManifestRevision(normalizedFileName);
        return IsValidRevision(manifestRevision) ? manifestRevision!.Trim() : null;
    }

    private static string? ResolveRegisteredMappingRevision(
        Guid? configurationVersion,
        IReadOnlyList<RegisteredSlotMappingEntry>? mappings)
    {
        if (configurationVersion is not { } version || version == Guid.Empty || mappings is null)
            return null;

        var ordered = new RegisteredSlotMappingEntry[mappings.Count];
        for (var i = 0; i < mappings.Count; i++)
        {
            var entry = mappings[i];
            if (entry.SlotId == Guid.Empty || string.IsNullOrWhiteSpace(entry.SlotCode))
                return null;

            ordered[i] = entry;
        }

        Array.Sort(ordered, CompareCanonical);

        var payload = new StringBuilder();
        payload.Append("map:v1\ncfg:")
            .Append(version.ToString("D"))
            .Append('\n');

        foreach (var entry in ordered)
        {
            var slotCode = entry.SlotCode;
            var meshBinding = entry.MeshBinding;
            var meshLength = meshBinding is null ? -1 : meshBinding.Length;
            payload.Append(entry.SlotId.ToString("D"))
                .Append('\u001f')
                .Append(slotCode.Length)
                .Append(':')
                .Append(slotCode)
                .Append('\u001f')
                .Append(meshLength)
                .Append(':')
                .Append(meshBinding ?? string.Empty)
                .Append('\n');
        }

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(payload.ToString()));
        return $"map:sha256:{Convert.ToHexStringLower(hash)}";
    }

    private static int CompareCanonical(RegisteredSlotMappingEntry left, RegisteredSlotMappingEntry right)
    {
        var idCompare = string.CompareOrdinal(left.SlotId.ToString("D"), right.SlotId.ToString("D"));
        if (idCompare != 0)
            return idCompare;

        var codeCompare = string.CompareOrdinal(left.SlotCode, right.SlotCode);
        if (codeCompare != 0)
            return codeCompare;

        return string.CompareOrdinal(left.MeshBinding ?? string.Empty, right.MeshBinding ?? string.Empty);
    }

    private static string? NormalizeModelFileName(string? modelFileName)
    {
        if (string.IsNullOrWhiteSpace(modelFileName))
            return null;

        var trimmed = modelFileName.Trim();
        if (trimmed.Contains('/') || trimmed.Contains('\\') || trimmed.Contains("..", StringComparison.Ordinal))
            return null;

        if (!string.Equals(Path.GetFileName(trimmed), trimmed, StringComparison.Ordinal))
            return null;

        var lower = trimmed.ToLowerInvariant();
        return lower == "outdoor_parking_lot_.glb" ? "outdoor_parking_lot.glb" : lower;
    }

    private static bool IsValidRevision(string? revision)
    {
        if (string.IsNullOrWhiteSpace(revision))
            return false;

        var trimmed = revision.Trim();
        return trimmed.Length <= MaxRevisionLength;
    }
}
