namespace SmartParking.FacilityService.Infrastructure.Availability;

/// <summary>
/// Configuration options for consuming Operations' private .3b resource availability endpoint.
/// </summary>
public sealed class FacilityResourceAvailabilityOptions
{
    public const string SectionName = "Discovery:ResourceAvailability";

    public bool Enabled { get; set; }

    public string? BaseAddress { get; set; }

    public int TimeoutMilliseconds { get; set; } = 2000;

    public int TokenLifetimeSeconds { get; set; } = 30;

    public int MaxInputAgeSeconds { get; set; } = 30;

    public int MaxResponseBytes { get; set; } = 786432;

    public string? PrivateKeyPath { get; set; }

    public string? PrivateKeyPem { get; set; }

    public string? KeyId { get; set; }

    public string? ModelAssetRootPath { get; set; }

    public Dictionary<string, string> ModelAssetManifest { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
