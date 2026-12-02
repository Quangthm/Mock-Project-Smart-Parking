using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.IdentityModel.Tokens.Jwt;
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
    public async Task InternalHistoryPipeline_AuthorizesUserServiceTokenAndRejectsInvalidTokens()
    {
        using var rsa = RSA.Create(2048);
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ParkingHistoryIntegration:Enabled"] = "true",
                ["ParkingHistoryIntegration:UserServicePublicKeyPem"] = rsa.ExportRSAPublicKeyPem(),
                ["Services:Key"] = "shared-service-key-must-not-authorize-history"
            })
            .Build();

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddConfiguration(configuration);
        builder.Services.AddAuthorization();
        builder.Services.AddUserServiceParkingHistoryAuthentication(configuration);
        await using var app = builder.Build();
        app.UseMiddleware<InternalServiceKeyMiddleware>();
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseEndpoints(endpoints =>
        {
            endpoints.MapPost("/internal/parking-sessions/history:read", () => Results.Ok())
                .RequireAuthorization(UserServiceParkingHistoryAuthentication.Scheme);
            endpoints.MapPost("/internal/parking-sessions/unrelated", () => Results.Ok());
        });
        await app.StartAsync();
        using var client = app.GetTestClient();

        using var valid = new HttpRequestMessage(HttpMethod.Post, "/internal/parking-sessions/history:read");
        valid.Headers.Authorization = new AuthenticationHeaderValue("Bearer",
            CreateToken(rsa, "SmartParking.UserService", "SmartParking.OperationService",
                UserServiceParkingHistoryAuthentication.Permission));
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(valid)).StatusCode);

        using var wrongAudience = new HttpRequestMessage(HttpMethod.Post, "/internal/parking-sessions/history:read");
        wrongAudience.Headers.Authorization = new AuthenticationHeaderValue("Bearer",
            CreateToken(rsa, "SmartParking.UserService", "SmartParking.FacilityService",
                UserServiceParkingHistoryAuthentication.Permission));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(wrongAudience)).StatusCode);

        using var missingPermission = new HttpRequestMessage(HttpMethod.Post, "/internal/parking-sessions/history:read");
        missingPermission.Headers.Authorization = new AuthenticationHeaderValue("Bearer",
            CreateToken(rsa, "SmartParking.UserService", "SmartParking.OperationService",
                "other:permission"));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(missingPermission)).StatusCode);

        using var sharedKeyOnly = new HttpRequestMessage(HttpMethod.Post, "/internal/parking-sessions/history:read");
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

    private static string CreateToken(
        RSA rsa,
        string issuer,
        string audience,
        string permission)
    {
        var now = DateTime.UtcNow;
        var token = new JwtSecurityToken(
            issuer,
            audience,
            [
                new Claim("sub", "SmartParking.UserService"),
                new Claim("sender", "SmartParking.UserService"),
                new Claim("permission", permission),
                new Claim("jti", Guid.NewGuid().ToString("N"))
            ],
            now,
            now.AddMinutes(1),
            new SigningCredentials(new RsaSecurityKey(rsa), SecurityAlgorithms.RsaSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
