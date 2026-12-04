using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using SmartParking.OperationService.Application.Common.Models.Exceptions;

namespace SmartParking.OperationService.Infrastructure.Reservations;

internal static class PaymentServiceToken
{
    private const string Issuer = "SmartParking.OperationService";
    private const string PaymentAudience = "SmartParking.PaymentService";

    internal static string Create(IConfiguration configuration, string permission)
    {
        try
        {
            var pem = configuration["ReservationIntegration:OperationsPrivateKeyPem"];
            if (configuration["ReservationIntegration:OperationsPrivateKeyPath"] is { Length: > 0 } privatePath)
                pem = File.ReadAllText(privatePath);
            if (string.IsNullOrWhiteSpace(pem)) throw Unavailable();

            using var rsa = RSA.Create();
            rsa.ImportFromPem(pem);
            if (rsa.KeySize < 2048) throw Unavailable();

            // Each call owns and disposes its RSA key. A cached signature provider would retain it.
            var key = new RsaSecurityKey(rsa) { CryptoProviderFactory = new() { CacheSignatureProviders = false } };
            var now = DateTime.UtcNow;
            var token = new JwtSecurityToken(Issuer, PaymentAudience,
                [
                    new Claim("sub", Issuer),
                    new Claim("sender", Issuer),
                    new Claim("permission", permission),
                    new Claim("role", "INTERNAL_SERVICE"),
                    new Claim("scope", "s2s"),
                    new Claim("jti", Guid.NewGuid().ToString("N"))
                ],
                now, now.AddMinutes(1), new SigningCredentials(key, SecurityAlgorithms.RsaSha256));
            return new JwtSecurityTokenHandler().WriteToken(token);
        }
        catch (Exception error) when (error is CryptographicException or IOException or UnauthorizedAccessException
                                          or ArgumentException)
        {
            throw Unavailable();
        }
    }

    private static ReservationGateException Unavailable() =>
        new(503, "OWNER_UNAVAILABLE", "Reservation commercial owner is unavailable.");
}
