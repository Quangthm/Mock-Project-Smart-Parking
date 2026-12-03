using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using SmartParking.OperationService.API.Authentication;
using SmartParking.OperationService.API.Middleware;

namespace SmartParking.OperationService.Tests;

public sealed class UserServiceParkingHistoryAuthenticationTests
{
    [Fact]
    public async Task ReusedDriverKeyAcceptsServiceTokenButRejectsOrdinaryDriverToken()
    {
        using var sharedKey = RSA.Create(2048);
        await using var app = await BuildApp(sharedKey.ExportRSAPublicKeyPem());
        using var client = app.GetTestClient();

        Assert.Equal(HttpStatusCode.OK, await SendHistoryAsync(client,
            CreateToken(sharedKey)));
        Assert.Equal(HttpStatusCode.Forbidden, await SendHistoryAsync(client,
            CreateToken(sharedKey,
                claims: [new Claim("sub", "driver-account"),
                    new Claim("sender", "SmartParking.UserService"),
                    new Claim("role", "DRIVER")])));
    }

    [Fact]
    public async Task SeparateHistoryKeyAcceptsItsTokenAndRejectsOtherSigningKeys()
    {
        using var driverKey = RSA.Create(2048);
        using var historyKey = RSA.Create(2048);
        await using var app = await BuildApp(historyKey.ExportRSAPublicKeyPem());
        using var client = app.GetTestClient();

        Assert.Equal(HttpStatusCode.OK, await SendHistoryAsync(client,
            CreateToken(historyKey)));
        Assert.Equal(HttpStatusCode.Unauthorized, await SendHistoryAsync(client,
            CreateToken(driverKey)));
    }

    [Fact]
    public async Task PublicVerificationFileIsSupported()
    {
        using var key = RSA.Create(2048);
        var path = Path.Combine(Path.GetTempPath(), $"smartpark-history-{Guid.NewGuid():N}.pem");
        await File.WriteAllTextAsync(path, key.ExportRSAPublicKeyPem());
        try
        {
            await using var app = await BuildApp(publicKeyPath: path);
            using var client = app.GetTestClient();
            Assert.Equal(HttpStatusCode.OK, await SendHistoryAsync(client, CreateToken(key)));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task InvalidTrustConfigurationFailsHistoryOnlyAndLeavesOtherRoutesAvailable()
    {
        using var key = RSA.Create(2048);
        var missingPath = Path.Combine(Path.GetTempPath(), $"smartpark-history-missing-{Guid.NewGuid():N}.pem");
        foreach (var configuration in new[]
        {
            new TrustConfiguration(),
            new TrustConfiguration(PublicKeyPem: "not a public key"),
            new TrustConfiguration(PublicKeyPath: missingPath),
            new TrustConfiguration(PublicKeyPem: key.ExportRSAPrivateKeyPem())
        })
        {
            await using var app = await BuildApp(configuration.PublicKeyPem, configuration.PublicKeyPath);
            using var client = app.GetTestClient();
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
            using var response = await SendHistoryResponseAsync(client, CreateToken(key));
            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            Assert.Contains("PARKING_HISTORY_TRUST_UNAVAILABLE", await response.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    public async Task InternalHistoryPipelineRejectsInvalidClaimsAndSharedKeyOnlyRequests()
    {
        using var key = RSA.Create(2048);
        await using var app = await BuildApp(key.ExportRSAPublicKeyPem());
        using var client = app.GetTestClient();

        Assert.Equal(HttpStatusCode.Unauthorized, await SendHistoryAsync(client,
            CreateToken(key, issuer: "unexpected-issuer")));
        Assert.Equal(HttpStatusCode.Unauthorized, await SendHistoryAsync(client,
            CreateToken(key, audience: "SmartParking.FacilityService")));
        Assert.Equal(HttpStatusCode.Unauthorized, await SendHistoryAsync(client,
            CreateToken(key, expiresAt: DateTime.UtcNow.AddMinutes(-1))));
        Assert.Equal(HttpStatusCode.Forbidden, await SendHistoryAsync(client,
            CreateToken(key, permission: "other:permission")));
        Assert.Equal(HttpStatusCode.Forbidden, await SendHistoryAsync(client,
            CreateToken(key, claims: [new Claim("sender", "SmartParking.UserService"),
                new Claim("permission", UserServiceParkingHistoryAuthentication.Permission)])));
        Assert.Equal(HttpStatusCode.Forbidden, await SendHistoryAsync(client,
            CreateToken(key, claims: [new Claim("sub", "SmartParking.UserService"),
                new Claim("permission", UserServiceParkingHistoryAuthentication.Permission)])));

        using var sharedKeyOnly = new HttpRequestMessage(
            HttpMethod.Post, "/internal/parking-sessions/history:read");
        sharedKeyOnly.Headers.Add("X-Service-Key", "shared-service-key-must-not-authorize-history");
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(sharedKeyOnly)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.PostAsync("/internal/parking-sessions/unrelated", null)).StatusCode);
        using var legacyKeySibling = new HttpRequestMessage(
            HttpMethod.Post, "/internal/parking-sessions/unrelated");
        legacyKeySibling.Headers.Add("X-Service-Key", "shared-service-key-must-not-authorize-history");
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(legacyKeySibling)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.GetAsync("/internal/parking-sessions/history:read")).StatusCode);
    }

    private static async Task<WebApplication> BuildApp(
        string? publicKeyPem = null,
        string? publicKeyPath = null)
    {
        var values = new Dictionary<string, string?>
        {
            ["Services:Key"] = "shared-service-key-must-not-authorize-history"
        };
        if (publicKeyPem is not null)
            values["ParkingHistoryIntegration:UserServicePublicKeyPem"] = publicKeyPem;
        if (publicKeyPath is not null)
            values["ParkingHistoryIntegration:UserServicePublicKeyPath"] = publicKeyPath;

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddConfiguration(configuration);
        builder.Services.AddAuthorization();
        builder.Services.AddUserServiceParkingHistoryAuthentication(configuration);
        var app = builder.Build();
        app.UseMiddleware<InternalServiceKeyMiddleware>();
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapGet("/health", () => Results.Ok());
        app.MapPost("/internal/parking-sessions/history:read", () => Results.Ok())
            .RequireAuthorization(UserServiceParkingHistoryAuthentication.Scheme);
        app.MapPost("/internal/parking-sessions/unrelated", () => Results.Ok());
        await app.StartAsync();
        return app;
    }

    private static async Task<HttpStatusCode> SendHistoryAsync(HttpClient client, string token)
    {
        using var response = await SendHistoryResponseAsync(client, token);
        return response.StatusCode;
    }

    private static async Task<HttpResponseMessage> SendHistoryResponseAsync(HttpClient client, string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/internal/parking-sessions/history:read");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.SendAsync(request);
    }

    private static string CreateToken(
        RSA rsa,
        string issuer = "SmartParking.UserService",
        string audience = "SmartParking.OperationService",
        string permission = UserServiceParkingHistoryAuthentication.Permission,
        IReadOnlyList<Claim>? claims = null,
        DateTime? expiresAt = null)
    {
        var now = DateTime.UtcNow;
        var expires = expiresAt ?? now.AddMinutes(1);
        var notBefore = expiresAt.HasValue && expiresAt.Value < now
            ? expires.AddMinutes(-1)
            : now;
        var token = new JwtSecurityToken(
            issuer,
            audience,
            claims ??
            [
                new Claim("sub", "SmartParking.UserService"),
                new Claim("sender", "SmartParking.UserService"),
                new Claim("permission", permission),
                new Claim("jti", Guid.NewGuid().ToString("N"))
            ],
            notBefore,
            expires,
            new SigningCredentials(new RsaSecurityKey(rsa), SecurityAlgorithms.RsaSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private sealed record TrustConfiguration(string? PublicKeyPem = null, string? PublicKeyPath = null);
}
