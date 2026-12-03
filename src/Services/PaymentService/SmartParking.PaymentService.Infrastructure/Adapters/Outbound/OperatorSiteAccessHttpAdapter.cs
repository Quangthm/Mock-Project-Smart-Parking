using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using SmartParking.PaymentService.Application.Common.Interfaces.Ports;
using SmartParking.PaymentService.Domain.Exceptions;

namespace SmartParking.PaymentService.Infrastructure.Adapters.Outbound;

public sealed class OperatorSiteAccessHttpAdapter(
    HttpClient userClient,
    IHttpContextAccessor httpContextAccessor) : IOperatorSiteAccessPort
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task ValidateOperatorSiteAsync(Guid siteId, Guid expectedTenantId, CancellationToken ct = default)
    {
        if (siteId == Guid.Empty)
            throw new PaymentDomainException(PaymentDomainException.OperatorSiteMismatch, "Refund order has no valid site scope.");

        var bearer = httpContextAccessor.HttpContext?.Request.Headers.Authorization.ToString();
        if (string.IsNullOrWhiteSpace(bearer))
            throw new PaymentDomainException(PaymentDomainException.Unauthorized, "Operator authentication is required.");

        if (!bearer.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            bearer = $"Bearer {bearer}";

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "api/operators/me");
            request.Headers.TryAddWithoutValidation("Authorization", bearer);
            using var response = await userClient.SendAsync(request, ct);

            if (response.StatusCode == HttpStatusCode.Unauthorized)
                throw new PaymentDomainException(PaymentDomainException.Unauthorized, "Session is invalid or revoked.");
            if (response.StatusCode == HttpStatusCode.Forbidden)
                throw new PaymentDomainException(PaymentDomainException.OperatorSiteMismatch, "Operator is not assigned to any parking site.");
            if (!response.IsSuccessStatusCode)
                throw new PaymentDomainException("IDENTITY_UNAVAILABLE", "Operator authority service is unavailable.");

            var envelope = await response.Content.ReadFromJsonAsync<OperatorsMeEnvelope>(JsonOptions, ct);
            var assignment = envelope?.Data?.SingleOrDefault(a => a.SiteId == siteId && a.TenantId != Guid.Empty);
            if (assignment is null)
                throw new PaymentDomainException(PaymentDomainException.OperatorSiteMismatch, "An operator cannot transition refunds outside their assigned parking site.");
            if (expectedTenantId != Guid.Empty && assignment.TenantId != expectedTenantId)
                throw new PaymentDomainException(PaymentDomainException.CrossTenantAccessDenied, "An operator cannot transition refunds belonging to another tenant.");
        }
        catch (PaymentDomainException)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException || (ex is OperationCanceledException && !ct.IsCancellationRequested))
        {
            throw new PaymentDomainException("IDENTITY_UNAVAILABLE", "Operator authority service is unavailable.");
        }
    }

    private sealed record OperatorsMeEnvelope(bool Success, OperatorAssignmentWire[]? Data);
    private sealed record OperatorAssignmentWire(Guid SiteId, Guid TenantId);
}
