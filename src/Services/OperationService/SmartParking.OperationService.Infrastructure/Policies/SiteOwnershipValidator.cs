using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using SmartParking.OperationService.Application.Common.Interfaces.Services;
using SmartParking.OperationService.Application.Common.Models.Exceptions;
using SmartParking.OperationService.Application.Policies.Ports;
using SmartParking.OperationService.Domain.Policies;
using SmartParking.OperationService.Domain.Reservations;
using SmartParking.OperationService.Infrastructure.PassPlans.Models;
using SmartParking.OperationService.Persistence;

namespace SmartParking.OperationService.Infrastructure.Policies;

public sealed class SiteOwnershipValidator(
    HttpClient facilityClient, IConfiguration configuration,
    ReservationDbContext db, IOwnerIdentityClient identityClient) : ISiteOwnershipValidator
{
    public async Task<Guid> ValidateOwnershipAsync(Guid? actorId, Guid siteId, CancellationToken ct)
    {
        var scope = await identityClient.GetOwnerScopeAsync(ct);
        if (scope.UserId == Guid.Empty || scope.TenantIds.Count == 0 || scope.TenantIds.Contains(Guid.Empty))
            throw new CrossLotAccessException("Owner authority could not be established.");

        var key = configuration["Services:Key"];
        if (string.IsNullOrWhiteSpace(key)) throw Unavailable();
        // Facility accepts at most 100 tenant IDs. Check every partition for contradictory attribution.
        Guid? tenant = null;
        foreach (var tenants in scope.TenantIds.Distinct().Chunk(100))
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "internal/sites/validate");
            request.Headers.Add("X-Service-Key", key);
            request.Content = JsonContent.Create(new FacilityValidateSiteRequestDto([siteId], tenants));
            try
            {
                using var response = await facilityClient.SendAsync(request, ct);
                if (response.StatusCode != System.Net.HttpStatusCode.OK) throw Unavailable();
                var sites = await response.Content.ReadFromJsonAsync<FacilityValidatedSiteDto[]>(ct);
                if (sites is { Length: 0 }) continue;
                if (tenant.HasValue || sites is not [{ } site] || site.Id != siteId ||
                    !tenants.Contains(site.TenantId)) throw Unavailable();
                tenant = site.TenantId;
            }
            catch (Exception error) when (error is HttpRequestException or JsonException ||
                error is OperationCanceledException && !ct.IsCancellationRequested)
            {
                throw Unavailable();
            }
        }
        if (tenant is null)
            throw new LotPolicyNotFoundException("SITE_NOT_FOUND", "Parking lot not found.");

        // Site-keyed policy revisions and drafts must retain their original tenant attribution.
        if (await db.OperationalPolicyDrafts.AnyAsync(p => p.SiteId == siteId && p.TenantId != tenant, ct) ||
            await db.Set<OperationalPolicyRow>().AnyAsync(p => p.SiteId == siteId && p.TenantId != tenant, ct))
            throw new CrossLotAccessException("Stored policy attribution conflicts with the site tenant.");
        return tenant.Value;
    }

    private static ReservationGateException Unavailable() =>
        new(503, "FACILITY_UNAVAILABLE", "Site ownership could not be verified.");
}
