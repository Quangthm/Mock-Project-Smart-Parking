using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using UserService.Application.Common.Interfaces.Services;
using UserService.Application.Common.Models.Exceptions;

namespace UserService.Infrastructure.Services;

public sealed class OperationsParkingHistoryClient(
    HttpClient client,
    IConfiguration configuration) : IOperationsParkingHistoryClient
{
    public async Task<IReadOnlyList<OperationsParkingSession>> ReadAsync(
        OperationsParkingHistoryRequest request,
        CancellationToken ct)
    {
        try
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, "internal/parking-sessions/history:read")
            {
                Content = JsonContent.Create(new
                {
                    accountId = request.AccountId,
                    status = request.Status,
                    vehicles = request.Vehicles.Select(v => new
                    {
                        vehicleId = v.VehicleId,
                        canonicalPlate = v.CanonicalPlate,
                        vehicleType = v.VehicleType,
                        registeredAt = v.RegisteredAt,
                        removedAt = v.RemovedAt
                    })
                })
            };
            message.Headers.Authorization = CreateServiceToken(configuration);
            using var response = await client.SendAsync(message, ct);

            if (!response.IsSuccessStatusCode)
                throw new AuthException("PARKING_HISTORY_DEPENDENCY_FAILED",
                    "Parking history is temporarily unavailable.", response.StatusCode == System.Net.HttpStatusCode.Unauthorized ? 502 : 503);

            var sessions = await response.Content.ReadFromJsonAsync<OperationsParkingSession[]>(ct);
            return sessions ?? throw new AuthException("PARKING_HISTORY_DEPENDENCY_FAILED",
                "Parking history returned an invalid response.", 502);
        }
        catch (HttpRequestException)
        {
            throw new AuthException("PARKING_HISTORY_DEPENDENCY_FAILED",
                "Parking history is temporarily unavailable.", 503);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new AuthException("PARKING_HISTORY_DEPENDENCY_FAILED",
                "Parking history is temporarily unavailable.", 503);
        }
        catch (JsonException)
        {
            throw new AuthException("PARKING_HISTORY_DEPENDENCY_FAILED",
                "Parking history returned an invalid response.", 502);
        }
    }

    private static AuthenticationHeaderValue CreateServiceToken(IConfiguration configuration)
    {
        var pem = configuration["ParkingHistoryIntegration:UserServicePrivateKeyPem"];
        var path = configuration["ParkingHistoryIntegration:UserServicePrivateKeyPath"];
        try
        {
            if (!string.IsNullOrWhiteSpace(path))
                pem = File.ReadAllText(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw SigningConfigurationUnavailable();
        }
        if (string.IsNullOrWhiteSpace(pem))
            throw SigningConfigurationUnavailable();

        try
        {
            using var rsa = RSA.Create();
            rsa.ImportFromPem(pem);
            if (rsa.KeySize < 2048)
                throw SigningConfigurationUnavailable();

            var key = new RsaSecurityKey(rsa)
            {
                CryptoProviderFactory = new() { CacheSignatureProviders = false }
            };
            var now = DateTime.UtcNow;
            var token = new JwtSecurityToken(
                "SmartParking.UserService",
                "SmartParking.OperationService",
                [
                    new Claim("sub", "SmartParking.UserService"),
                    new Claim("sender", "SmartParking.UserService"),
                    new Claim("permission", "parking-sessions:history:read"),
                    new Claim("jti", Guid.NewGuid().ToString("N"))
                ],
                now,
                now.AddMinutes(1),
                new SigningCredentials(key, SecurityAlgorithms.RsaSha256));
            return new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(token));
        }
        catch (AuthException)
        {
            throw;
        }
        catch (Exception exception) when (exception is ArgumentException or CryptographicException or FormatException)
        {
            throw SigningConfigurationUnavailable();
        }
    }

    private static AuthException SigningConfigurationUnavailable() =>
        new("PARKING_HISTORY_UNAVAILABLE", "Parking history signing is not configured.", 503);
}
