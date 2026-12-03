using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using SmartParking.FacilityService.Application;
using SmartParking.FacilityService.Domain;

namespace SmartParking.FacilityService.Infrastructure;

public sealed class OwnerIdentityClient(
    HttpClient client,
    IHttpContextAccessor context,
    ILogger<OwnerIdentityClient>? logger = null) : IOwnerAuthorizer, IOwnerScopeReader
{
    public async Task<IdentityScope> ScopeAsync(CancellationToken ct)
    {
        var bearer = context.HttpContext?.Request.Headers.Authorization.ToString();
        if (string.IsNullOrWhiteSpace(bearer))
        {
            logger?.LogWarning("Owner scope rejected: Missing Authorization header");
            throw new StructureException("UNAUTHENTICATED", "Sign in as an Owner.");
        }
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "api/auth/owner-scope");
            request.Headers.TryAddWithoutValidation("Authorization", bearer);
            using var response = await client.SendAsync(request, ct);
            if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            {
                logger?.LogWarning("Identity service rejected token: 401 Unauthorized");
                throw new StructureException("UNAUTHENTICATED", "Session is invalid or revoked.");
            }
            if (response.StatusCode == System.Net.HttpStatusCode.Forbidden)
            {
                logger?.LogWarning("Identity service rejected scope: 403 Forbidden");
                throw new StructureException("FORBIDDEN", "Owner access is required.");
            }
            if (!response.IsSuccessStatusCode)
            {
                logger?.LogError("Identity service returned status {StatusCode}", response.StatusCode);
                throw new StructureException("IDENTITY_UNAVAILABLE", "Identity service is unavailable.");
            }
            var result = await response.Content.ReadFromJsonAsync<IdentityScope>(ct);
            return result is { UserId: var id, TenantIds: not null } && id != Guid.Empty ? result : throw new StructureException("IDENTITY_UNAVAILABLE", "Invalid identity response.");
        }
        catch (Exception e) when (e is HttpRequestException or JsonException || e is OperationCanceledException && !ct.IsCancellationRequested)
        {
            logger?.LogError(e, "Identity service request failed");
            throw new StructureException("IDENTITY_UNAVAILABLE", "Identity service is unavailable.");
        }
    }
    public async Task<bool> IsOwnerAsync(OwnerScope owner, CancellationToken ct)
    {
        var scope = await ScopeAsync(ct);
        return scope.UserId == owner.UserId && scope.TenantIds.Contains(owner.TenantId);
    }
}
