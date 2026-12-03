using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Ports;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Services;
using SmartParking.NotificationAuditService.Domain.Exceptions;

namespace SmartParking.NotificationAuditService.Infrastructure.Adapters.Outbound;

public sealed class StaffSupportScopeHttpAdapter(
    HttpClient userClient,
    IHttpContextAccessor httpContextAccessor,
    ICurrentUserService currentUser,
    ILogger<StaffSupportScopeHttpAdapter> logger) : IStaffSupportScopeResolver
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<StaffSupportScope> ResolveCurrentStaffScopeAsync(CancellationToken ct = default)
    {
        var role = currentUser.UserRole ?? string.Empty;
        if (string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase)
            || string.Equals(role, "PLATFORM_ADMIN", StringComparison.OrdinalIgnoreCase))
        {
            return new StaffSupportScope(true, false, new HashSet<Guid>(), new HashSet<Guid>());
        }

        var isOwner = string.Equals(role, "Owner", StringComparison.OrdinalIgnoreCase)
            || string.Equals(role, "BUSINESS_OWNER", StringComparison.OrdinalIgnoreCase);

        var tenantIds = new HashSet<Guid>();
        var siteIds = new HashSet<Guid>();

        var bearer = httpContextAccessor.HttpContext?.Request.Headers.Authorization.ToString();
        if (string.IsNullOrWhiteSpace(bearer))
            throw new NotificationForbiddenException("Verified staff bearer credentials are required.");

        if (!bearer.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            bearer = $"Bearer {bearer}";

        if (isOwner)
        {
            var dto = await FetchAuthoritativeScopeAsync<OwnerScopeWire>(
                "api/auth/owner-scope?permission=PARKING_MANAGE",
                bearer,
                "Owner support scope could not be verified.",
                ct);
            if (dto?.TenantIds is not null)
            {
                foreach (var tid in dto.TenantIds.Where(id => id != Guid.Empty))
                    tenantIds.Add(tid);
            }
        }
        else
        {
            var envelope = await FetchAuthoritativeScopeAsync<OperatorsMeEnvelope>(
                "api/operators/me",
                bearer,
                "Operator site scope could not be verified.",
                ct);
            if (envelope?.Data is not null)
            {
                foreach (var item in envelope.Data)
                {
                    if (item.TenantId != Guid.Empty) tenantIds.Add(item.TenantId);
                    if (item.SiteId != Guid.Empty) siteIds.Add(item.SiteId);
                }
            }
        }

        return new StaffSupportScope(false, isOwner, tenantIds, siteIds);
    }

    private async Task<T?> FetchAuthoritativeScopeAsync<T>(
        string endpoint,
        string bearer,
        string errorMessage,
        CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, endpoint);
            request.Headers.TryAddWithoutValidation("Authorization", bearer);
            using var response = await userClient.SendAsync(request, ct);

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "Staff support scope lookup {Endpoint} returned HTTP {StatusCode}.",
                    endpoint,
                    (int)response.StatusCode);
                throw new NotificationForbiddenException(errorMessage);
            }

            return await response.Content.ReadFromJsonAsync<T>(JsonOptions, ct);
        }
        catch (NotificationForbiddenException)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning(ex, "Staff support scope lookup {Endpoint} failed.", endpoint);
            throw new NotificationForbiddenException(errorMessage);
        }
    }

    private sealed record OwnerScopeWire(Guid[]? TenantIds);
    private sealed record OperatorsMeEnvelope(bool Success, OperatorAssignmentWire[]? Data);
    private sealed record OperatorAssignmentWire(Guid SiteId, Guid TenantId);
}
