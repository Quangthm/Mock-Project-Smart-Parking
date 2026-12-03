using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using SmartParking.OperationService.API.Middleware;
using SmartParking.OperationService.API.ResourceAvailability;

namespace SmartParking.OperationService.API.Authentication;

internal static class FacilityDiscoveryAuthentication
{
    internal const string Scheme = "FacilityDiscoveryService";
    internal const string Policy = "FacilityResourceAvailabilityRead";
    internal const string Permission = "discovery:resource-availability:read";
    private const string Issuer = "SmartParking.FacilityService";
    private const string Audience = "SmartParking.OperationService";

    internal static void AddFacilityDiscovery(this IServiceCollection services, ResourceAvailabilityOptions settings)
    {
        services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
        {
            var previous = options.ForwardDefaultSelector;
            options.ForwardDefaultSelector = ctx => ResourceAvailabilityEndpoint.IsCanonical(ctx) ? Scheme : previous?.Invoke(ctx);
        });
        services.AddAuthentication().AddJwtBearer(Scheme, options =>
        {
            options.MapInboundClaims = false;
            options.IncludeErrorDetails = false;
            options.SaveToken = false;
            options.TokenValidationParameters = new()
            {
                ValidateIssuerSigningKey = true, IssuerSigningKey = settings.VerificationKey,
                ValidAlgorithms = [SecurityAlgorithms.RsaSha256], RequireSignedTokens = true,
                ValidateIssuer = true, ValidIssuer = Issuer, ValidateAudience = true, ValidAudience = Audience,
                RequireExpirationTime = true, ValidateLifetime = true, ClockSkew = ResourceAvailabilityOptions.PositiveSkew
            };
            options.Events = new()
            {
                OnMessageReceived = context =>
                {
                    var headers = context.Request.Headers.Authorization;
                    if (headers.Count != 1 || headers[0] is not { Length: <= 8192 } bearer || bearer.Contains(','))
                        context.Fail("Invalid service credential.");
                    return Task.CompletedTask;
                },
                OnTokenValidated = context =>
                {
                    if (context.SecurityToken is not JsonWebToken jwt || !ValidIdentity(jwt, context.Principal!))
                        context.Fail("Invalid service identity.");
                    return Task.CompletedTask;
                },
                OnChallenge = context =>
                {
                    context.HandleResponse();
                    return ApiErrors.WriteAsync(context.HttpContext, 401, "UNAUTHENTICATED", "A service credential is required.",
                        errors: Array.Empty<string>(), ct: context.HttpContext.RequestAborted);
                },
                OnForbidden = context => ApiErrors.WriteAsync(context.HttpContext, 403, "FORBIDDEN", "Access is denied.",
                    errors: Array.Empty<string>(), ct: context.HttpContext.RequestAborted)
            };
        });
        services.AddAuthorization(options => options.AddPolicy(Policy, policy => policy.AddAuthenticationSchemes(Scheme)
            .RequireAuthenticatedUser().RequireClaim("permission", Permission)));
    }

    private static bool ValidIdentity(JsonWebToken jwt, ClaimsPrincipal principal)
    {
        try
        {
            var strict = new JsonDocumentOptions { AllowDuplicateProperties = false, MaxDepth = 8 };
            using var header = JsonDocument.Parse(Base64UrlEncoder.DecodeBytes(jwt.EncodedHeader), strict);
            using var payload = JsonDocument.Parse(Base64UrlEncoder.DecodeBytes(jwt.EncodedPayload), strict);
            var claims = payload.RootElement;
            bool StringIs(string key, string expected) => claims.TryGetProperty(key, out var v) &&
                v.ValueKind == JsonValueKind.String && v.GetString() == expected;
            bool SignedId(string key) => claims.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String &&
                v.TryGetGuid(out var id) && id != Guid.Empty && principal.FindAll(key).Count() == 1;
            return StringIs("iss", Issuer) && StringIs("sub", Issuer) && StringIs("sender", Issuer) &&
                jwt.Audiences.SequenceEqual([Audience]) && SignedId("tenantId") && SignedId("siteId") &&
                (!claims.TryGetProperty("permission", out var permission) || permission.ValueKind == JsonValueKind.String) &&
                claims.TryGetProperty("iat", out var issuance) && issuance.TryGetInt64(out var issued) &&
                claims.TryGetProperty("exp", out var expiry) && expiry.TryGetInt64(out var expires) &&
                issued > 0 && issued <= DateTimeOffset.UtcNow.Add(ResourceAvailabilityOptions.PositiveSkew).ToUnixTimeSeconds() &&
                expires > issued && expires - issued <= ResourceAvailabilityOptions.MaxTokenLifetime.TotalSeconds;
        }
        catch (Exception ex) when (ex is JsonException or FormatException or InvalidOperationException)
        {
            return false;
        }
    }
}
