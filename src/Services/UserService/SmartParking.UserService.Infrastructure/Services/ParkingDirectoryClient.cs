using Microsoft.Extensions.Hosting;
using System.Net.Http.Json;
using System.Text.Json;
using UserService.Application.Common.Interfaces.Services;
using UserService.Application.Common.Models.Exceptions;

namespace UserService.Infrastructure.Services;

public sealed class ParkingDirectoryClient(HttpClient client, IHostEnvironment? environment = null) : IParkingDirectory
{
    private static AuthException Unavailable() => new("PARKING_UNAVAILABLE", "Parking service is unavailable. Please retry.", 503);
    public async Task ProvisionOwnerSiteAsync(Guid applicationId, Guid tenantId, string name, string email, string phone,
        UserService.Application.DTOs.OwnerLotSetupDto lot, CancellationToken ct)
    {
        try
        {
            using var response = await client.PutAsJsonAsync($"internal/owner-onboarding/{applicationId}", new { tenantId, name, email, phone, lot }, ct);
            if (!response.IsSuccessStatusCode) throw Unavailable();
        }
        catch (HttpRequestException) { throw Unavailable(); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw Unavailable(); }
    }

    public async Task ProvisionTenantAsync(Guid tenantId, string name, string email, string phone, CancellationToken ct)
    {
        try
        {
            using var response = await client.PutAsJsonAsync($"internal/tenants/{tenantId}", new { name, email, phone }, ct);
            if (!response.IsSuccessStatusCode) throw Unavailable();
        }
        catch (HttpRequestException) { throw Unavailable(); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw Unavailable(); }
        catch (JsonException) { throw Unavailable(); }
    }
    public async Task<DirectorySite?> ReadAdditionalSiteAsync(Guid siteId, Guid tenantId, Guid ownerId, DateTimeOffset reviewedAt, CancellationToken ct)
    {
        if (environment?.IsDevelopment() != true) return null;
        var sites = await ValidateAsync(new { siteIds = new[] { siteId }, tenantIds = new[] { tenantId },
            additionalSiteOwnerId = ownerId, ownerReviewedAt = reviewedAt }, ct);
        if (sites is []) return null;
        if (sites is not [{ } site] || site.Id != siteId || site.TenantId != tenantId ||
            site.AdditionalSiteLotType is not ("outdoor" or "multi_storey" or "basement")) throw Unavailable();
        return site;
    }

    public Task<IReadOnlyList<DirectorySite>> ActiveSitesAsync(Guid[] siteIds, Guid[] tenantIds, CancellationToken ct) =>
        ValidateAsync(new { siteIds, tenantIds }, ct);

    private async Task<IReadOnlyList<DirectorySite>> ValidateAsync(object body, CancellationToken ct)
    {
        try
        {
            using var response = await client.PostAsJsonAsync("internal/sites/validate", body, ct);
            if (!response.IsSuccessStatusCode) throw Unavailable();
            return await response.Content.ReadFromJsonAsync<DirectorySite[]>(ct) ?? throw Unavailable();
        }
        catch (HttpRequestException) { throw Unavailable(); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw Unavailable(); }
        catch (JsonException) { throw Unavailable(); }
    }
}
