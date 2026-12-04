using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.WebUtilities;
using SmartParking.OperationService.Application.Discovery;

namespace SmartParking.OperationService.Infrastructure.Clients;

public sealed class DiscoveryOwners(IHttpClientFactory clients, DiscoveryOrigins origins, Microsoft.Extensions.Configuration.IConfiguration configuration) : IDiscoveryOwners
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        RespectRequiredConstructorParameters = true,
        NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.Strict
    };

    public async Task<FacilityPage> Sites(SearchFilter filter, string? cursor, CancellationToken ct)
    {
        if (origins.Facility is null) throw DiscoveryFailure.Unavailable();
        var query = new Dictionary<string, string?>
        {
            ["lat"] = filter.Lat.ToString("R", CultureInfo.InvariantCulture),
            ["lon"] = filter.Lon.ToString("R", CultureInfo.InvariantCulture),
            ["radiusKm"] = filter.RadiusKm.ToString("R", CultureInfo.InvariantCulture),
            ["vehicleType"] = filter.VehicleType,
            ["limit"] = "100"
        };
        if (filter.LotType is not null) query["lotType"] = filter.LotType;
        if (cursor is not null) query["cursor"] = cursor;
        using var request = new HttpRequestMessage(HttpMethod.Get,
            new Uri(origins.Facility, QueryHelpers.AddQueryString("/api/public/parking-sites", query)));
        return await Read<FacilityPage>("discovery-facility", request, ct);
    }

    public async Task<DiscoveryCapacityScope> ReadScanStructureAsync(Guid tenantId, Guid siteId, CancellationToken ct)
    {
        using var request = CandidateRequest();
        request.Content = JsonContent.Create(new { purpose = "SIMULATED_SCAN", sites = new[] { new { siteId } }, vehicleType = "CAR" });
        var batch = await Read<ScanCandidateBatch>("discovery-facility", request, ct, ScanJson);
        if (!UtcPoint(batch.AsOf, out var observed) || !UtcPoint(batch.At, out var point) ||
            point != observed || batch.StartAt.HasValue || batch.EndAt.HasValue ||
            batch.Items is not [var item] || item is null || item.SiteId != siteId || item.TenantId != tenantId ||
            tenantId == Guid.Empty || siteId == Guid.Empty || item.ConfigurationVersion == Guid.Empty ||
            !item.RegisteredMembershipComplete || item.Slots is null || item.Slots.Length > DiscoveryCapacityScope.MaxRegisteredIdsPerBatch)
            throw DiscoveryFailure.Unavailable();

        var ids = new HashSet<Guid>();
        var resources = new List<Domain.Reservations.NamedCapacityResource>(item.Slots.Length);
        foreach (var row in item.Slots)
        {
            if (row is null || row.SlotId == Guid.Empty || !ids.Add(row.SlotId)) throw DiscoveryFailure.Unavailable();
            resources.Add(new(row.SlotId, ["CAR"], row.Eligible, null, row.FixedBackup));
        }
        return new(tenantId, siteId, item.ConfigurationVersion, observed, resources, true, false);
    }

    private static readonly JsonSerializerOptions ScanJson = new(Json) { AllowDuplicateProperties = false };

    private static bool UtcPoint(string? value, out DateTimeOffset point)
    {
        point = default;
        return value is not null && (value.EndsWith('Z') || value.EndsWith("+00:00", StringComparison.Ordinal)) &&
            DateTimeOffset.TryParseExact(value, ["yyyy-MM-dd'T'HH:mm:ssK", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK"],
                CultureInfo.InvariantCulture, DateTimeStyles.None, out point) && point != default;
    }

    public async Task<CandidateBatch> Candidates(DiscoverySite[] sites, SearchFilter filter, DateTimeOffset at, CancellationToken ct)
    {
        using var request = CandidateRequest();
        request.Content = JsonContent.Create(new { sites = sites.Select(s => new { s.SiteId, s.ConfigurationVersion }),
            filter.VehicleType, at, startAt = filter.StartAt?.ToUniversalTime(), endAt = filter.EndAt?.ToUniversalTime() });
        return await Read<CandidateBatch>("discovery-facility", request, ct, ScanJson);
    }

    public async Task<PriceBatch> Prices(PricingSiteScope[] sites, SearchFilter filter, DateTimeOffset at, CancellationToken ct)
    {
        if (origins.Payment is null) throw DiscoveryFailure.Unavailable();
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(origins.Payment, "/internal/discovery/prices:read"));
        try
        {
            request.Headers.Authorization = new("Bearer", Reservations.PaymentServiceToken.Create(configuration, "discovery:prices:read"));
        }
        catch (Application.Common.Models.Exceptions.ReservationGateException) { throw DiscoveryFailure.Unavailable(); }
        request.Content = JsonContent.Create(new { sites, filter.VehicleType, at, filter.StartAt, filter.EndAt });
        return await Read<PriceBatch>("discovery-payment", request, ct);
    }

    private HttpRequestMessage CandidateRequest()
    {
        if (origins.Facility is null) throw DiscoveryFailure.Unavailable();
        try
        {
            var authorization = Reservations.FacilityServiceToken.Create(configuration, "discovery:slot-candidates:read");
            return new HttpRequestMessage(HttpMethod.Post, new Uri(origins.Facility, "/internal/discovery/v1/slot-candidates:read"))
            {
                Headers = { Authorization = authorization }
            };
        }
        catch (Exception error) when (error is System.Security.Cryptography.CryptographicException or IOException or UnauthorizedAccessException or ArgumentException)
        { throw DiscoveryFailure.Unavailable(); }
    }

    private async Task<T> Read<T>(string name, HttpRequestMessage request, CancellationToken ct, JsonSerializerOptions? options = null) where T : class
    {
        try
        {
            using var client = clients.CreateClient(name);
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if (response.StatusCode != System.Net.HttpStatusCode.OK)
            {
                var status = (int)response.StatusCode;
                if (status is 404 or 409) throw DiscoveryFailure.Changed();
                if (status is 408 or 504) throw new DiscoveryFailure(504, "DEPENDENCY_TIMEOUT");
                if (status == 429)
                {
                    int? seconds = response.Headers.RetryAfter?.Delta is { } delay
                        ? (int)Math.Clamp(Math.Ceiling(delay.TotalSeconds), 1, 300) : null;
                    throw new DiscoveryFailure(429, "RATE_LIMITED", seconds);
                }
                throw DiscoveryFailure.Unavailable();
            }
            const int maxBytes = 512 * 1024;
            if (response.Content.Headers.ContentLength > maxBytes) throw DiscoveryFailure.Unavailable();
            await response.Content.LoadIntoBufferAsync(maxBytes, ct);
            var bytes = await response.Content.ReadAsByteArrayAsync(ct);
            if (bytes.Length > maxBytes) throw DiscoveryFailure.Unavailable();
            var envelope = JsonSerializer.Deserialize<DiscoveryEnvelope<T>>(bytes, options ?? Json);
            return envelope is { Success: true, Data: not null } ? envelope.Data : throw DiscoveryFailure.Unavailable();
        }
        catch (Exception e) when (e is HttpRequestException or IOException or JsonException or NotSupportedException)
        {
            throw DiscoveryFailure.Unavailable();
        }
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed record ScanCandidateBatch(string AsOf, string At, [property: JsonRequired] DateTimeOffset? StartAt,
        [property: JsonRequired] DateTimeOffset? EndAt, ScanCandidateSite[] Items);

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed record ScanCandidateSite(Guid TenantId, Guid SiteId, Guid ConfigurationVersion,
        bool RegisteredMembershipComplete, ScanCandidateSlot[] Slots);

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed record ScanCandidateSlot(Guid SlotId, [property: JsonRequired] bool? Eligible,
        [property: JsonRequired] bool? FixedBackup);
}
