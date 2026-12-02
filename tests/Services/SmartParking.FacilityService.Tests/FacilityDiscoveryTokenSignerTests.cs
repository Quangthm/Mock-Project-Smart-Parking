using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using SmartParking.FacilityService.Infrastructure.Availability;

namespace SmartParking.FacilityService.Tests;

public sealed class FacilityDiscoveryTokenSignerTests
{
    private static readonly Guid TenantId = Guid.Parse("11111111-1111-4111-8111-111111111111");
    private static readonly Guid SiteId = Guid.Parse("22222222-2222-4222-8222-222222222222");

    [Fact]
    public async Task CreateToken_SignsRs256JwtWithExactContractClaimsAndShortLifetime()
    {
        using var rsa = RSA.Create(2048);
        using var signer = new RsaFacilityDiscoveryTokenSigner(rsa, tokenLifetimeSeconds: 30, keyId: "facility-test-kid");
        var issuedAt = new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

        var jwt = signer.CreateToken(TenantId, SiteId, issuedAt);

        Assert.True("Bearer ".Length + jwt.Length <= RsaFacilityDiscoveryTokenSigner.MaxAuthorizationHeaderLength);

        using var publicRsa = RSA.Create();
        publicRsa.ImportParameters(rsa.ExportParameters(includePrivateParameters: false));

        var handler = new JsonWebTokenHandler { MapInboundClaims = false };
        var validation = await handler.ValidateTokenAsync(jwt, new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new RsaSecurityKey(publicRsa) { KeyId = "facility-test-kid" },
            ValidateIssuer = true,
            ValidIssuer = RsaFacilityDiscoveryTokenSigner.Issuer,
            ValidateAudience = true,
            ValidAudience = RsaFacilityDiscoveryTokenSigner.Audience,
            ValidateLifetime = false,
            RequireSignedTokens = true,
            RequireExpirationTime = true,
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256]
        });

        Assert.True(validation.IsValid);
        var parsed = handler.ReadJsonWebToken(jwt);
        Assert.Equal(SecurityAlgorithms.RsaSha256, parsed.Alg);
        Assert.Equal(RsaFacilityDiscoveryTokenSigner.Issuer, parsed.Issuer);
        Assert.Equal(RsaFacilityDiscoveryTokenSigner.Subject, parsed.Subject);
        Assert.Equal(RsaFacilityDiscoveryTokenSigner.Sender, parsed.GetClaim("sender").Value);
        Assert.Equal(RsaFacilityDiscoveryTokenSigner.Audience, Assert.Single(parsed.Audiences));
        Assert.Equal(RsaFacilityDiscoveryTokenSigner.Permission, parsed.GetClaim("permission").Value);
        Assert.Equal(TenantId.ToString("D"), parsed.GetClaim("tenantId").Value);
        Assert.Equal(SiteId.ToString("D"), parsed.GetClaim("siteId").Value);

        var iat = long.Parse(parsed.GetClaim("iat").Value);
        var exp = long.Parse(parsed.GetClaim("exp").Value);
        Assert.Equal(issuedAt.ToUnixTimeSeconds(), iat);
        Assert.Equal(30, exp - iat);
        Assert.True(exp - iat <= RsaFacilityDiscoveryTokenSigner.MaxLifetimeSeconds);
    }

    [Fact]
    public void CreateToken_RejectsWeakKeyMissingKeyEmptyScopeOrLifetimeOver60Seconds()
    {
        using var weakRsa = RSA.Create(1024);
        Assert.Throws<InvalidOperationException>(() => new RsaFacilityDiscoveryTokenSigner(weakRsa));

        using var unconfigured = new RsaFacilityDiscoveryTokenSigner(
            Options.Create(new FacilityResourceAvailabilityOptions { Enabled = true }));
        Assert.Throws<InvalidOperationException>(() => unconfigured.CreateToken(TenantId, SiteId));

        using var validRsa = RSA.Create(2048);
        using var overTtlSigner = new RsaFacilityDiscoveryTokenSigner(validRsa, tokenLifetimeSeconds: 61);
        Assert.Throws<InvalidOperationException>(() => overTtlSigner.CreateToken(TenantId, SiteId));

        using var validSigner = new RsaFacilityDiscoveryTokenSigner(validRsa, tokenLifetimeSeconds: 30);
        Assert.Throws<ArgumentException>(() => validSigner.CreateToken(Guid.Empty, SiteId));
        Assert.Throws<ArgumentException>(() => validSigner.CreateToken(TenantId, Guid.Empty));
    }
}
