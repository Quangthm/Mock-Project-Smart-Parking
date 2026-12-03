using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;

namespace SmartParking.OperationService.API.ResourceAvailability;

public sealed class ResourceAvailabilityOptions
{
    public const string Section = "Discovery:ResourceAvailability";
    public const int RequestBytes = 1024 * 1024;
    public const int ResponseBytes = 768 * 1024;
    public const int Permits = 16;
    public static readonly TimeSpan Deadline = TimeSpan.FromMilliseconds(1500);
    public static readonly TimeSpan PositiveSkew = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan MaxTokenLifetime = TimeSpan.FromMinutes(1);
    public TimeSpan InputMaxAge { get; private init; }
    public int ResponseLimit { get; private init; }
    public RsaSecurityKey? VerificationKey { get; private init; }

    public static ResourceAvailabilityOptions Load(IConfiguration configuration)
    {
        var section = configuration.GetSection(Section);
        if (!bool.TryParse(section["Enabled"], out var enabled) || !enabled ||
            !int.TryParse(section["MaxInputAgeSeconds"] ?? "30", out var age) || age is <= 0 or > 30 ||
            !int.TryParse(section["MaxResponseBytes"] ?? ResponseBytes.ToString(), out var size) || size is <= 0 or > ResponseBytes ||
            string.IsNullOrWhiteSpace(section["FacilityPublicKeyPath"])) return new();
        try
        {
            var pem = File.ReadAllText(section["FacilityPublicKeyPath"]!);
            var encoded = pem.AsSpan().Trim();
            if (!PemEncoding.TryFind(encoded, out var fields) || fields.Location.GetOffsetAndLength(encoded.Length).Length != encoded.Length ||
                encoded[fields.Label] is not ("PUBLIC KEY" or "RSA PUBLIC KEY")) return new();
            using var rsa = RSA.Create();
            rsa.ImportFromPem(encoded);
            if (rsa.KeySize < 2048) return new();
            return new() { VerificationKey = new(rsa.ExportParameters(false)), InputMaxAge = TimeSpan.FromSeconds(age), ResponseLimit = size };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or CryptographicException or NotSupportedException)
        {
            return new();
        }
    }
}
