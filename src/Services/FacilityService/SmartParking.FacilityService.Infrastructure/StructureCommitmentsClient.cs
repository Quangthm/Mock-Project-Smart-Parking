using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using SmartParking.FacilityService.Application;
using SmartParking.FacilityService.Domain;

namespace SmartParking.FacilityService.Infrastructure;

public sealed class StructureCommitmentsClient(
    HttpClient client,
    ILogger<StructureCommitmentsClient>? logger = null) : IStructureCommitments
{
    public async Task<CommitmentSnapshot> ReadSnapshotAsync(Guid tenantId, Guid siteId, CancellationToken ct)
    {
        try
        {
            using var response = await client.PostAsJsonAsync($"internal/structure/{siteId}/snapshot", new { tenantId }, ct);
            if (!response.IsSuccessStatusCode)
            {
                await LogDownstreamFailureAsync("snapshot read", siteId, response, ct);
                throw Unavailable();
            }
            var snapshot = await response.Content.ReadFromJsonAsync<CommitmentSnapshot>(ct) ?? throw Unavailable();
            if (snapshot.ProtectedSlots is null || snapshot.OccupiedSlots is null) throw Unavailable();
            return snapshot;
        }
        catch (Exception e) when (e is HttpRequestException or JsonException || e is OperationCanceledException && !ct.IsCancellationRequested)
        {
            logger?.LogError(e, "Failed to read structure commitments snapshot for SiteId {SiteId}", siteId);
            throw Unavailable();
        }
    }


    [Obsolete("Legacy 2PC method retained only until SmartParking.UserService.Tests/StructureHttpContractTests.cs is updated by UserService owner.")]
    public async Task<CommitmentSnapshot> AcquireAsync(
        Guid tenantId, Guid siteId, Guid token, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await client.PutAsJsonAsync(
                $"internal/structure/{siteId}/{token}", new { tenantId }, cancellationToken);
            if (response.StatusCode == System.Net.HttpStatusCode.Conflict)
                throw new StructureException("STRUCTURE_BUSY", "Another edit has a pending hold.");
            if (!response.IsSuccessStatusCode)
            {
                await LogDownstreamFailureAsync("hold acquire", siteId, response, cancellationToken);
                throw Unavailable();
            }

            var snapshot = await response.Content.ReadFromJsonAsync<CommitmentSnapshot>(cancellationToken);
            return snapshot?.ProtectedSlots is not null ? snapshot : throw Unavailable();
        }
        catch (Exception error) when (IsTransportFailure(error, cancellationToken))
        {
            logger?.LogError(error, "Failed to acquire structure commitments for SiteId {SiteId} with Token {Token}", siteId, token);
            throw Unavailable();
        }
    }

    [Obsolete("Legacy 2PC method retained only until SmartParking.UserService.Tests/StructureHttpContractTests.cs is updated by UserService owner.")]
    public async Task ReleaseAsync(
        Guid tenantId, Guid siteId, Guid token, StructureOutcome? outcome,
        CancellationToken cancellationToken)
    {
        try
        {
            using var response = await client.PostAsJsonAsync(
                $"internal/structure/{siteId}/{token}/release",
                new { tenantId, outcome }, cancellationToken);
            if (response.StatusCode == System.Net.HttpStatusCode.Conflict)
                throw new StructureException("STRUCTURE_BUSY", "Another edit has a pending hold.");
            if (!response.IsSuccessStatusCode)
            {
                await LogDownstreamFailureAsync("hold release", siteId, response, cancellationToken);
                throw Unavailable();
            }
        }
        catch (Exception error) when (IsTransportFailure(error, cancellationToken))
        {
            logger?.LogError(error, "Failed to release structure commitments for SiteId {SiteId} with Token {Token}", siteId, token);
            throw Unavailable();
        }
    }

    public async Task ForceReleaseAsync(
        Guid tenantId, Guid siteId, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await client.DeleteAsync(
                $"internal/structure/{siteId}/holds?tenantId={tenantId}", cancellationToken);
            if (response.StatusCode == System.Net.HttpStatusCode.Conflict)
                throw new StructureException("STRUCTURE_BUSY", "Another edit has a pending hold.");
            if (!response.IsSuccessStatusCode) throw Unavailable();
        }
        catch (Exception error) when (IsTransportFailure(error, cancellationToken))
        {
            logger?.LogError(error, "Failed to force release structure commitments holds for SiteId {SiteId}", siteId);
            throw Unavailable();
        }
    }

    // Reads the downstream response body for diagnostics before failing closed. The body is
    // truncated and only the operation, site, status code and truncated body are logged; request
    // headers, service keys and tokens are never logged.
    private async Task LogDownstreamFailureAsync(
        string operation, Guid siteId, HttpResponseMessage response, CancellationToken ct)
    {
        string body;
        try
        {
            body = await response.Content.ReadAsStringAsync(ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            body = "<unreadable response body>";
        }
        if (body.Length > 512) body = body[..512];
        logger?.LogError(
            "Structure commitments {Operation} for SiteId {SiteId} returned downstream status {StatusCode}. Response body: {ResponseBody}",
            operation, siteId, (int)response.StatusCode, body);
    }

    private static bool IsTransportFailure(Exception error, CancellationToken cancellationToken)
        => error is HttpRequestException or JsonException ||
           error is OperationCanceledException && !cancellationToken.IsCancellationRequested;

    private static StructureException Unavailable()
        => new("COMMITMENTS_UNAVAILABLE", "Reservation synchronization is pending; retry after recovery.");
}
