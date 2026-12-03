using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using SmartParking.OperationService.Application.Common.Interfaces.Services;
using SmartParking.OperationService.Domain.Incidents;

namespace SmartParking.OperationService.Infrastructure.Clients;

public sealed class FacilitySlotStatusReader(HttpClient client, IHttpContextAccessor httpContextAccessor)
    : ISiteSlotStatusReader
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<SiteSlotSnapshot>> ReadSiteSlotsAsync(Guid siteId, CancellationToken ct)
    {
        var bearer = httpContextAccessor.HttpContext?.Request.Headers.Authorization.ToString();
        if (string.IsNullOrWhiteSpace(bearer))
            throw new IncidentDomainException(401, "UNAUTHENTICATED", "Sign in as an assigned operator.");

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"api/parking-lots/{siteId:D}/operational-layout");
            request.Headers.TryAddWithoutValidation("Authorization", bearer);
            using var response = await client.SendAsync(request, ct);

            if (response.StatusCode == HttpStatusCode.Unauthorized)
                throw new IncidentDomainException(401, "UNAUTHENTICATED", "Session is invalid or revoked.");
            if (response.StatusCode == HttpStatusCode.Forbidden)
                throw new IncidentDomainException(403, "OPERATOR_LOT_UNASSIGNED", "This parking site is not assigned to the current operator.");
            if (response.StatusCode == HttpStatusCode.NotFound)
                throw new IncidentDomainException(404, "SITE_NOT_FOUND", "Parking site was not found.");
            if (!response.IsSuccessStatusCode)
                throw Unavailable();

            var envelope = await response.Content.ReadFromJsonAsync<FacilityLayoutEnvelopeDto>(JsonOptions, ct);
            if (envelope is not { Success: true, Data.Slots: not null })
                throw Unavailable();

            return envelope.Data.Slots
                .Where(s => s.SlotId != Guid.Empty)
                .Select(s => new SiteSlotSnapshot(
                    s.SlotId,
                    s.SlotCode ?? s.SlotId.ToString(),
                    string.IsNullOrWhiteSpace(s.SupportedVehicleType) ? "CAR" : s.SupportedVehicleType.Trim().ToUpperInvariant(),
                    string.IsNullOrWhiteSpace(s.PhysicalState) ? "UNKNOWN" : s.PhysicalState.Trim().ToUpperInvariant(),
                    string.IsNullOrWhiteSpace(s.ReservationState) ? "UNRESERVED" : s.ReservationState.Trim().ToUpperInvariant()))
                .ToArray();
        }
        catch (IncidentDomainException)
        {
            throw;
        }
        catch (Exception error) when (error is HttpRequestException or JsonException ||
                                      error is OperationCanceledException && !ct.IsCancellationRequested)
        {
            throw Unavailable();
        }
    }

    private static IncidentDomainException Unavailable() =>
        new(503, "FACILITY_UNAVAILABLE", "Facility slot status authority is unavailable.");
}
