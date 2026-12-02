using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace SmartParking.OperationService.API.Authentication;

public static class UserServiceParkingHistoryAuthentication
{
    public const string Scheme = "UserServiceParkingHistory";
    public const string Permission = "parking-sessions:history:read";

    public static IServiceCollection AddUserServiceParkingHistoryAuthentication(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var enabled = configuration.GetValue<bool>("ParkingHistoryIntegration:Enabled");
        var pem = configuration["ParkingHistoryIntegration:UserServicePublicKeyPem"];
        if (enabled && configuration["ParkingHistoryIntegration:UserServicePublicKeyPath"] is { Length: > 0 } path)
            pem = File.ReadAllText(path);

        RsaSecurityKey? key = null;
        if (enabled)
        {
            if (string.IsNullOrWhiteSpace(pem))
                throw new InvalidOperationException("Configure the UserService public key.");
            using var rsa = RSA.Create();
            rsa.ImportFromPem(pem);
            if (rsa.KeySize < 2048)
                throw new InvalidOperationException("UserService RSA key must be at least 2048 bits.");
            key = new RsaSecurityKey(rsa.ExportParameters(false));
        }

        services.AddAuthentication().AddJwtBearer(Scheme, options =>
        {
            options.MapInboundClaims = false;
            options.IncludeErrorDetails = false;
            options.TokenValidationParameters = new()
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = key,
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
                OnTokenValidated = context =>
                {
                    if (!enabled)
                        context.Fail("Parking history integration is disabled.");
                    return Task.CompletedTask;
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
}
