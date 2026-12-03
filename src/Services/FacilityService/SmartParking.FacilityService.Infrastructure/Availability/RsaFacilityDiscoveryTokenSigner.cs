using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using SmartParking.FacilityService.Application.Availability;

namespace SmartParking.FacilityService.Infrastructure.Availability;

/// <summary>
/// Signs short-lived RS256 service tokens for <c>POST /internal/discovery/v1/resource-availability:read</c>.
/// </summary>
public sealed class RsaFacilityDiscoveryTokenSigner : IFacilityDiscoveryTokenSigner, IDisposable
{
    public const string Issuer = "SmartParking.FacilityService";
    public const string Subject = "SmartParking.FacilityService";
    public const string Sender = "SmartParking.FacilityService";
    public const string Audience = "SmartParking.OperationService";
    public const string Permission = "discovery:resource-availability:read";
    public const int MinKeyBits = 2048;
    public const int MaxLifetimeSeconds = 60;
    public const int MaxAuthorizationHeaderLength = 8192;

    private readonly JsonWebTokenHandler _tokenHandler = new() { SetDefaultTimesOnTokenCreation = false };
    private readonly Lazy<RSA?> _ownedKey;
    private readonly RSA? _injectedKey;
    private readonly int _lifetimeSeconds;
    private readonly string? _keyId;
    private readonly bool _ownsKey;

    public RsaFacilityDiscoveryTokenSigner(IOptions<FacilityResourceAvailabilityOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var cfg = options.Value;
        _lifetimeSeconds = cfg.TokenLifetimeSeconds;
        _keyId = string.IsNullOrWhiteSpace(cfg.KeyId) ? null : cfg.KeyId.Trim();
        _ownsKey = true;
        _ownedKey = new Lazy<RSA?>(() => LoadConfiguredKey(cfg), LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public RsaFacilityDiscoveryTokenSigner(
        RSA privateKey,
        int tokenLifetimeSeconds = 30,
        string? keyId = null,
        bool ownsKey = false)
    {
        ArgumentNullException.ThrowIfNull(privateKey);
        if (privateKey.KeySize < MinKeyBits)
            throw new InvalidOperationException($"Facility discovery RSA private key must be at least {MinKeyBits} bits.");

        _injectedKey = privateKey;
        _lifetimeSeconds = tokenLifetimeSeconds;
        _keyId = string.IsNullOrWhiteSpace(keyId) ? null : keyId.Trim();
        _ownsKey = ownsKey;
        _ownedKey = new Lazy<RSA?>(() => _injectedKey, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public string CreateToken(Guid tenantId, Guid siteId, DateTimeOffset? issuedAt = null)
    {
        if (tenantId == Guid.Empty)
            throw new ArgumentException("tenantId must not be empty.", nameof(tenantId));
        if (siteId == Guid.Empty)
            throw new ArgumentException("siteId must not be empty.", nameof(siteId));
        if (_lifetimeSeconds is < 1 or > MaxLifetimeSeconds)
            throw new InvalidOperationException($"TokenLifetimeSeconds must be between 1 and {MaxLifetimeSeconds}.");

        var rsa = _injectedKey ?? _ownedKey.Value
            ?? throw new InvalidOperationException("Facility discovery RS256 signing key is not configured.");

        if (rsa.KeySize < MinKeyBits)
            throw new InvalidOperationException($"Facility discovery RSA private key must be at least {MinKeyBits} bits.");

        var now = (issuedAt ?? DateTimeOffset.UtcNow).ToUniversalTime();
        var issuedUnix = now.ToUnixTimeSeconds();
        if (issuedUnix <= 0)
            throw new ArgumentOutOfRangeException(nameof(issuedAt), "iat must be a positive Unix timestamp.");

        var expiresAt = DateTimeOffset.FromUnixTimeSeconds(issuedUnix + _lifetimeSeconds).UtcDateTime;
        var securityKey = new RsaSecurityKey(rsa) { KeyId = _keyId };
        var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.RsaSha256);

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = Audience,
            IssuedAt = DateTimeOffset.FromUnixTimeSeconds(issuedUnix).UtcDateTime,
            Expires = expiresAt,
            SigningCredentials = credentials,
            Claims = new Dictionary<string, object>
            {
                ["sub"] = Subject,
                ["sender"] = Sender,
                ["permission"] = Permission,
                ["tenantId"] = tenantId.ToString("D"),
                ["siteId"] = siteId.ToString("D")
            }
        };

        var token = _tokenHandler.CreateToken(descriptor);
        if (token.Length + "Bearer ".Length > MaxAuthorizationHeaderLength)
            throw new InvalidOperationException("Generated service authorization header exceeds 8,192 characters.");

        return token;
    }

    public void Dispose()
    {
        if (_ownsKey && _ownedKey.IsValueCreated)
            _ownedKey.Value?.Dispose();
    }

    private static RSA? LoadConfiguredKey(FacilityResourceAvailabilityOptions cfg)
    {
        string? pem = null;
        if (!string.IsNullOrWhiteSpace(cfg.PrivateKeyPath))
        {
            var path = cfg.PrivateKeyPath.Trim();
            if (!File.Exists(path))
                throw new InvalidOperationException($"Configured PrivateKeyPath '{path}' does not exist.");
            pem = File.ReadAllText(path);
        }
        else if (!string.IsNullOrWhiteSpace(cfg.PrivateKeyPem))
        {
            pem = cfg.PrivateKeyPem;
        }

        if (string.IsNullOrWhiteSpace(pem))
            return null;

        var rsa = RSA.Create();
        try
        {
            rsa.ImportFromPem(pem);
            if (rsa.KeySize < MinKeyBits)
                throw new InvalidOperationException($"Facility discovery RSA private key must be at least {MinKeyBits} bits.");
            return rsa;
        }
        catch
        {
            rsa.Dispose();
            throw;
        }
    }
}
