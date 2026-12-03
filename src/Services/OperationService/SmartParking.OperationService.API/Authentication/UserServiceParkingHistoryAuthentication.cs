using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using SmartParking.OperationService.API.Middleware;

namespace SmartParking.OperationService.API.Authentication;

public static class UserServiceParkingHistoryAuthentication
{
    public const string Scheme = "UserServiceParkingHistory";
    public const string Permission = "parking-sessions:history:read";
    private const string VerificationKeyUnavailableItem = "ParkingHistoryVerificationKeyUnavailable";

    public static IServiceCollection AddUserServiceParkingHistoryAuthentication(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var key = new Lazy<RsaSecurityKey>(
            () => LoadVerificationKey(configuration),
            LazyThreadSafetyMode.ExecutionAndPublication);

        services.AddAuthentication().AddJwtBearer(Scheme, options =>
        {
            options.MapInboundClaims = false;
            options.IncludeErrorDetails = false;
            options.TokenValidationParameters = new()
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKeyResolver = (_, _, _, _) => [key.Value],
                ValidateIssuer = true,
                ValidIssuer = "SmartParking.UserService",
                ValidateAudience = true,
                ValidAudience = "SmartParking.OperationService",
                ValidateLifetime = true,
                RequireExpirationTime = true,
                RequireSignedTokens = true,
                ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
                ClockSkew = TimeSpan.FromSeconds(5)
            };
            options.Events = new JwtBearerEvents
            {
                OnMessageReceived = context =>
                {
                    try
                    {
                        _ = key.Value;
                    }
                    catch (Exception exception) when (IsVerificationKeyConfigurationError(exception))
                    {
                        context.HttpContext.Items[VerificationKeyUnavailableItem] = true;
                        context.NoResult();
                    }
                    return Task.CompletedTask;
                },
                OnChallenge = async context =>
                {
                    context.HandleResponse();
                    var unavailable = context.HttpContext.Items.ContainsKey(VerificationKeyUnavailableItem);
                    await ApiErrors.WriteAsync(
                        context.HttpContext,
                        unavailable ? StatusCodes.Status503ServiceUnavailable : StatusCodes.Status401Unauthorized,
                        unavailable ? "PARKING_HISTORY_TRUST_UNAVAILABLE" : "UNAUTHENTICATED",
                        unavailable
                            ? "Parking history authentication is temporarily unavailable."
                            : "Authentication is required.",
                        ct: context.HttpContext.RequestAborted);
                },
                OnForbidden = async context =>
                {
                    await ApiErrors.WriteAsync(context.HttpContext, StatusCodes.Status403Forbidden,
                        "FORBIDDEN", "Access is denied.", ct: context.HttpContext.RequestAborted);
                }
            };
        });
        services.AddAuthorization(options => options.AddPolicy(Scheme, policy =>
            policy.AddAuthenticationSchemes(Scheme)
                .RequireAuthenticatedUser()
                .RequireClaim("sub", "SmartParking.UserService")
                .RequireClaim("sender", "SmartParking.UserService")
                .RequireClaim("permission", Permission)));
        return services;
    }

    private static RsaSecurityKey LoadVerificationKey(IConfiguration configuration)
    {
        var pem = configuration["ParkingHistoryIntegration:UserServicePublicKeyPem"];
        var path = configuration["ParkingHistoryIntegration:UserServicePublicKeyPath"];
        if (!string.IsNullOrWhiteSpace(path))
            pem = File.ReadAllText(path);
        if (string.IsNullOrWhiteSpace(pem) ||
            pem.Contains("PRIVATE KEY", StringComparison.Ordinal))
            throw new InvalidOperationException("Configure a UserService public RSA key.");

        using var rsa = RSA.Create();
        rsa.ImportFromPem(pem);
        if (rsa.KeySize < 2048)
            throw new InvalidOperationException("UserService RSA key must be at least 2048 bits.");
        return new RsaSecurityKey(rsa.ExportParameters(false));
    }

    private static bool IsVerificationKeyConfigurationError(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or ArgumentException or
            CryptographicException or InvalidOperationException;
}
