using Microsoft.EntityFrameworkCore;
using SmartParking.OperationService.Persistence;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using SmartParking.OperationService.Application.Common.Interfaces.Services;
using SmartParking.OperationService.Application.Common.Models.Exceptions;
using SmartParking.OperationService.Application.Policies.Ports;

namespace SmartParking.OperationService.Infrastructure.Clients;

public sealed class SiteAppealAuthorizer(
    HttpClient userClient,
    IHttpContextAccessor httpContextAccessor,
    ISiteOwnershipValidator ownerSiteValidator,
    IOwnerIdentityClient identity, ReservationDbContext db) : ISiteAppealAuthorizer
{
    public Task<IReadOnlyList<AppealSiteActor>> ListAppealReviewerScopesAsync(Guid siteId, CancellationToken ct = default) =>
        AuthorizeSiteAccessAsync(siteId, true, db.FinancialAppeals.Where(a => a.SiteId == siteId)
            .Select(a => a.TenantId), allowActiveSite: true, ct);

    public async Task<AppealSiteActor> RequireSiteAppealReviewerAsync(Guid siteId, Guid appealId, CancellationToken ct = default) =>
        (await AuthorizeSiteAccessAsync(siteId, true, db.FinancialAppeals.Where(a => a.SiteId == siteId && a.Id == appealId)
            .Select(a => a.TenantId), allowActiveSite: false, ct)).Single();

    public async Task<AppealSiteActor> RequireSessionFineReaderAsync(Guid siteId, Guid sessionId, CancellationToken ct = default) =>
        (await AuthorizeSiteAccessAsync(siteId, false, db.ParkingSessions.Where(s => s.SiteId == siteId && s.Id == sessionId)
            .Select(s => s.TenantId), allowActiveSite: false, ct)).Single();

    public async Task<AppealSiteActor> RequireSiteOperatorOrOwnerAsync(Guid siteId, CancellationToken ct = default) =>
        (await AuthorizeSiteAccessAsync(siteId, false, null, allowActiveSite: true, ct)).Single();

    private async Task<IReadOnlyList<AppealSiteActor>> AuthorizeSiteAccessAsync(
        Guid siteId, bool requireAppealReviewPermission, IQueryable<Guid>? recordTenants,
        bool allowActiveSite, CancellationToken ct)
    {
        var user = httpContextAccessor.HttpContext?.User;
        if (user?.Identity?.IsAuthenticated != true)
            throw new ReservationGateException(401, "UNAUTHENTICATED", "Authentication is required.");

        var role = user.FindFirst("role")?.Value ?? user.FindFirst(ClaimTypes.Role)?.Value ?? string.Empty;

        if (string.Equals(role, "owner", StringComparison.OrdinalIgnoreCase)
            || string.Equals(role, "BUSINESS_OWNER", StringComparison.OrdinalIgnoreCase))
        {
            var userId = ReadGuid(user, "sub") ?? ReadGuid(user, ClaimTypes.NameIdentifier)
                ?? throw new ReservationGateException(401, "UNAUTHENTICATED", "User identity is missing.");
            if (recordTenants is not null)
            {
                var scope = await identity.GetOwnerScopeAsync(ct);
                if (scope.UserId != userId || scope.TenantIds.Contains(Guid.Empty))
                    throw new ReservationGateException(403, "FORBIDDEN", "Owner scope could not be verified.");
                var tenantIds = scope.TenantIds.ToArray();
                var matches = await recordTenants.Where(id => tenantIds.Contains(id)).Distinct().ToListAsync(ct);
                if (matches.Count != 0)
                    return matches.Select(id => new AppealSiteActor(userId, id, siteId, "OWNER")).ToArray();
                if (!allowActiveSite)
                    throw new ReservationGateException(404, requireAppealReviewPermission ? "APPEAL_NOT_FOUND" : "PARKING_SESSION_NOT_FOUND",
                        requireAppealReviewPermission ? "Appeal was not found." : "Parking session was not found.");
            }
            var tenantId = await ownerSiteValidator.ValidateOwnershipAsync(userId, siteId, ct);
            return [new AppealSiteActor(userId, tenantId, siteId, "OWNER")];
        }

        if (string.Equals(role, "operator", StringComparison.OrdinalIgnoreCase)
            || string.Equals(role, "SITE_OPERATOR", StringComparison.OrdinalIgnoreCase))
        {
            var bearer = httpContextAccessor.HttpContext?.Request.Headers.Authorization.ToString();
            if (string.IsNullOrWhiteSpace(bearer))
                throw new ReservationGateException(401, "UNAUTHENTICATED", "Sign in as an assigned operator.");

            var userId = ReadGuid(user, "sub") ?? ReadGuid(user, ClaimTypes.NameIdentifier)
                ?? throw new ReservationGateException(401, "UNAUTHENTICATED", "Operator identity is missing.");

            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, "api/operators/me");
                request.Headers.TryAddWithoutValidation("Authorization", bearer);
                using var response = await userClient.SendAsync(request, ct);
                if (response.StatusCode == HttpStatusCode.Unauthorized)
                    throw new ReservationGateException(401, "UNAUTHENTICATED", "Session is invalid or revoked.");
                if (response.StatusCode == HttpStatusCode.Forbidden)
                    throw new ReservationGateException(403, "OPERATOR_LOT_UNASSIGNED", "This parking site is not assigned to the current operator.");
                if (!response.IsSuccessStatusCode)
                    throw new ReservationGateException(503, "IDENTITY_UNAVAILABLE", "Operator authority service is unavailable.");

                var envelope = await response.Content.ReadFromJsonAsync<OperatorsMeEnvelope>(cancellationToken: ct);
                var assignment = envelope?.Data?.SingleOrDefault(a => a.SiteId == siteId);
                if (assignment is null || assignment.TenantId == Guid.Empty)
                    throw new ReservationGateException(403, "OPERATOR_LOT_UNASSIGNED", "This parking site is not assigned to the current operator.");

                var permissions = assignment.Permissions ?? [];
                if (requireAppealReviewPermission &&
                    !permissions.Contains("APPEAL_REVIEW", StringComparer.OrdinalIgnoreCase))
                {
                    throw new ReservationGateException(403, "MISSING_APPEAL_REVIEW_PERMISSION", "Operator lacks APPEAL_REVIEW permission for this site.");
                }

                return [new AppealSiteActor(userId, assignment.TenantId, siteId, "OPERATOR")];
            }
            catch (ReservationGateException)
            {
                throw;
            }
            catch (Exception error) when (error is HttpRequestException or JsonException || (error is OperationCanceledException && !ct.IsCancellationRequested))
            {
                throw new ReservationGateException(503, "IDENTITY_UNAVAILABLE", "Operator authority service is unavailable.");
            }
        }

        throw new ReservationGateException(403, "FORBIDDEN", "Only authorized Operators or Site Owners may review site appeals.");
    }

    private static Guid? ReadGuid(ClaimsPrincipal principal, string claimType) =>
        Guid.TryParse(principal.FindFirst(claimType)?.Value, out var id) && id != Guid.Empty ? id : null;

    private sealed record OperatorsMeEnvelope(bool Success, OperatorAssignmentDto[]? Data);
    private sealed record OperatorAssignmentDto(Guid SiteId, Guid TenantId, string[]? Permissions);
}
