using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;

namespace SmartParking.OperationService.Infrastructure.Authentication;

public static class ConsumerAuthenticationRegistration
{
    private const string DependencyFailure = "SmartParking.Authentication.KeysUnavailable";
    public static bool KeysUnavailable(HttpContext context) => context.Items.ContainsKey(DependencyFailure);

    public static bool IsConfigured(IConfiguration configuration, bool allowLoopbackHttp = false)
    {
        var issuer = configuration["JwtValidation:Issuer"];
        var audience = configuration["JwtValidation:Audience"];
        var address = configuration["JwtValidation:JwksUri"];
        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(audience) ||
            !Uri.TryCreate(address, UriKind.Absolute, out var endpoint) || endpoint.Scheme is not ("https" or "http"))
            return false;
        return endpoint.Scheme == "https" ||
            configuration.GetValue<bool>("JwtValidation:AllowInsecureTransport") ||
            (allowLoopbackHttp && endpoint.IsLoopback);
    }

    public static IServiceCollection AddConsumerAuthentication(
        this IServiceCollection services,
        IConfiguration configuration,
        bool allowLoopbackHttp = false)
    {
        var issuer = configuration["JwtValidation:Issuer"];
        var audience = configuration["JwtValidation:Audience"];
        var address = configuration["JwtValidation:JwksUri"];
        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(audience) ||
            !Uri.TryCreate(address, UriKind.Absolute, out var endpoint) || endpoint.Scheme is not ("https" or "http"))
            throw new InvalidOperationException("Configure JwtValidation issuer, audience and trusted JWKS URL.");
        if (endpoint.Scheme != "https" &&
            !IsInsecureTransportAllowed(configuration, endpoint) &&
            !(allowLoopbackHttp && endpoint.IsLoopback))
            throw new InvalidOperationException("JWKS requires HTTPS unless protected/local HTTP is explicitly configured.");

        services.TryAddSingleton(TimeProvider.System);
        services.AddHttpClient("SmartParking.Jwks").ConfigurePrimaryHttpMessageHandler(() =>
            new HttpClientHandler { AllowAutoRedirect = false });
        services.AddSingleton(provider => new JwksConfigurationManager(
            provider.GetRequiredService<IHttpClientFactory>().CreateClient("SmartParking.Jwks"),
            endpoint, issuer, provider.GetRequiredService<TimeProvider>()));
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<JwksConfigurationManager>((options, manager) =>
            {
                options.MapInboundClaims = false;
                options.IncludeErrorDetails = false;
                options.ConfigurationManager = manager;
                options.RefreshOnIssuerKeyNotFound = true;
                var skewSeconds = configuration.GetValue<int?>("JwtValidation:ClockSkewSeconds");
                options.TokenValidationParameters = new()
                {
                    ValidateIssuer = true, ValidIssuer = issuer,
                    ValidateAudience = true, ValidAudience = audience,
                    ValidateLifetime = true, RequireExpirationTime = true,
                    ValidateIssuerSigningKey = true, RequireSignedTokens = true,
                    ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
                    ClockSkew = skewSeconds is >= 0 ? TimeSpan.FromSeconds(skewSeconds.Value) : TimeSpan.FromSeconds(30),
                    NameClaimType = "sub", RoleClaimType = "role"
                };
                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        if ((context.Request.Path.StartsWithSegments("/ws/parking-lots") ||
                             context.Request.Path == "/hubs/reservation-progress") &&
                            context.Request.Query.TryGetValue("access_token", out var token) &&
                            token.Count == 1 &&
                            !string.IsNullOrWhiteSpace(token[0]))
                        {
                            context.Token = token[0];
                        }
                        return Task.CompletedTask;
                    },
                    OnTokenValidated = context =>
                    {
                        if (!HasIdentity(context.Principal))
                        {
                            context.Fail("Required identity claims are invalid.");
                            return Task.CompletedTask;
                        }
                        if (context.Principal?.Identity is ClaimsIdentity identity &&
                            identity.FindFirst("sub")?.Value is { } sub &&
                            identity.FindFirst(ClaimTypes.Name) is null)
                        {
                            identity.AddClaim(new Claim(ClaimTypes.Name, sub));
                        }
                        if (context.SecurityToken.ValidTo != DateTime.MinValue)
                        {
                            context.Properties.ExpiresUtc = new DateTimeOffset(
                                DateTime.SpecifyKind(context.SecurityToken.ValidTo, DateTimeKind.Utc));
                        }
                        return Task.CompletedTask;
                    },
                    OnAuthenticationFailed = context =>
                    {
                        for (Exception? error = context.Exception; error is not null; error = error.InnerException)
                            if (error is JwksUnavailableException) context.HttpContext.Items[DependencyFailure] = true;
                        return Task.CompletedTask;
                    }
                };
            });
        services.AddAuthorization();
        return services;
    }

    private static bool IsInsecureTransportAllowed(IConfiguration configuration, Uri endpoint)
    {
        var configured = configuration.GetValue<bool?>("JwtValidation:AllowInsecureTransport");
        if (configured is { } value) return value;
        var environment = configuration["ASPNETCORE_ENVIRONMENT"] ?? configuration["DOTNET_ENVIRONMENT"];
        if (string.Equals(environment, "Development", StringComparison.OrdinalIgnoreCase)) return true;
        return endpoint.IsLoopback || !endpoint.Host.Contains('.');
    }

    private static bool HasIdentity(ClaimsPrincipal? principal) => principal is not null &&
        HasGuid(principal, "sub") && HasGuid(principal, "account_id") &&
        principal.FindAll("role").Count() == 1 && !string.IsNullOrWhiteSpace(principal.FindFirst("role")?.Value);

    private static bool HasGuid(ClaimsPrincipal principal, string type) =>
        principal.FindAll(type).Count() == 1 && Guid.TryParse(principal.FindFirst(type)?.Value, out var id) && id != Guid.Empty;

}
