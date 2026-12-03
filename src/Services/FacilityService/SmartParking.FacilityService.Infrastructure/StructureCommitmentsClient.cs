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
            if (!response.IsSuccessStatusCode) throw Unavailable();
            var snapshot = await response.Content.ReadFromJsonAsync<CommitmentSnapshot>(ct) ?? throw Unavailable();
            if (snapshot.ProtectedSlots is null) throw Unavailable();
            return snapshot;
        }
        catch (Exception e) when (e is HttpRequestException or JsonException || e is OperationCanceledException && !ct.IsCancellationRequested)
        {
            logger?.LogError(e, "Failed to read structure commitments snapshot for SiteId {SiteId}", siteId);
            throw Unavailable();
        }
    }


    public async Task<CommitmentSnapshot> AcquireAsync(
        Guid tenantId, Guid siteId, Guid token, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await client.PutAsJsonAsync(
                $"internal/structure/{siteId}/{token}", new { tenantId }, cancellationToken);
            if (response.StatusCode == System.Net.HttpStatusCode.Conflict)
                throw new StructureException("STRUCTURE_BUSY", "Another edit has a pending hold.");
            if (!response.IsSuccessStatusCode) throw Unavailable();

            var snapshot = await response.Content.ReadFromJsonAsync<CommitmentSnapshot>(cancellationToken);
            return snapshot?.ProtectedSlots is not null ? snapshot : throw Unavailable();
        }
        catch (Exception error) when (IsTransportFailure(error, cancellationToken))
        {
            logger?.LogError(error, "Failed to acquire structure commitments for SiteId {SiteId} with Token {Token}", siteId, token);
            throw Unavailable();
        }
    }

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
            if (!response.IsSuccessStatusCode) throw Unavailable();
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

    private static bool IsTransportFailure(Exception error, CancellationToken cancellationToken)
        => error is HttpRequestException or JsonException ||
           error is OperationCanceledException && !cancellationToken.IsCancellationRequested;

    private static StructureException Unavailable()
        => new("COMMITMENTS_UNAVAILABLE", "Reservation synchronization is pending; retry after recovery.");
}