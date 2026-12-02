using System.Net.Http.Headers;
using Microsoft.Extensions.Options;
using SmartParking.FacilityService.Application.Availability;

namespace SmartParking.FacilityService.Infrastructure.Availability;

/// <summary>
/// HTTP client consuming Operations' canonical .3b <c>POST /internal/discovery/v1/resource-availability:read</c> endpoint.
/// </summary>
public sealed class ResourceAvailabilityClient(
    HttpClient httpClient,
    IFacilityDiscoveryTokenSigner tokenSigner,
    IOptions<FacilityResourceAvailabilityOptions> options) : IResourceAvailabilityClient
{
    public const string CanonicalPath = "internal/discovery/v1/resource-availability:read";
    public const int MaxAllowedTimeoutMilliseconds = 2000;
    public const int MaxAllowedResponseBytes = ResourceAvailabilityWireSerializer.MaxResponseBytes;

    public bool IsEnabled => options.Value.Enabled;

    public async Task<ResourceAvailabilityReadResult> ReadAsync(
        ResourceAvailabilityReadRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var cfg = options.Value;
        if (!cfg.Enabled)
        {
            return ResourceAvailabilityReadResult.Failure(
                503,
                ResourceAvailabilityErrorCode.DependencyUnavailable,
                "Private resource availability client is disabled.");
        }

        var (payload, validationFailure) = ResourceAvailabilityWireSerializer.SerializeRequest(request);
        if (validationFailure is not null || payload is null)
            return validationFailure!;

        string token;
        try
        {
            token = tokenSigner.CreateToken(request.Binding.TenantId, request.Binding.SiteId);
        }
        catch (Exception ex)
        {
            return ResourceAvailabilityReadResult.Failure(
                503,
                ResourceAvailabilityErrorCode.DependencyUnavailable,
                $"Service credential signing failed: {ex.Message}");
        }

        var timeoutMs = Math.Clamp(cfg.TimeoutMilliseconds, 1, MaxAllowedTimeoutMilliseconds);
        var maxResponseBytes = Math.Clamp(cfg.MaxResponseBytes, 1, MaxAllowedResponseBytes);

        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        linkedCts.CancelAfter(TimeSpan.FromMilliseconds(timeoutMs));

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, CanonicalPath);
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        httpRequest.Content = new ByteArrayContent(payload);
        httpRequest.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json")
        {
            CharSet = "utf-8"
        };

        try
        {
            using var response = await httpClient.SendAsync(
                httpRequest,
                HttpCompletionOption.ResponseHeadersRead,
                linkedCts.Token);

            var (bodyBytes, exceededLimit) = await ReadCappedBodyAsync(
                response.Content,
                maxResponseBytes,
                linkedCts.Token);

            if (exceededLimit)
            {
                return ResourceAvailabilityReadResult.Failure(
                    503,
                    ResourceAvailabilityErrorCode.DependencyUnavailable,
                    "Resource availability response exceeded the maximum byte cap.");
            }

            if (!response.IsSuccessStatusCode)
                return ResourceAvailabilityWireSerializer.ParseErrorResponse((int)response.StatusCode, bodyBytes);

            var visibleIds = request.Visible.Resources.Select(static r => r.SlotId).ToHashSet();
            return ResourceAvailabilityWireSerializer.ParseSuccessResponse(
                bodyBytes,
                request.Binding,
                visibleIds);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return ResourceAvailabilityReadResult.Failure(
                504,
                ResourceAvailabilityErrorCode.DependencyTimeout,
                "Resource availability request timed out.");
        }
        catch (HttpRequestException)
        {
            return ResourceAvailabilityReadResult.Failure(
                503,
                ResourceAvailabilityErrorCode.DependencyUnavailable,
                "Resource availability service is unreachable.");
        }
    }

    private static async Task<(byte[] Bytes, bool ExceededLimit)> ReadCappedBodyAsync(
        HttpContent content,
        int maxBytes,
        CancellationToken ct)
    {
        if (content.Headers.ContentLength is { } contentLength && contentLength > maxBytes)
            return ([], true);

        await using var stream = await content.ReadAsStreamAsync(ct);
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        var total = 0;

        while (true)
        {
            var read = await stream.ReadAsync(chunk, ct);
            if (read == 0)
                break;

            total += read;
            if (total > maxBytes)
                return ([], true);

            buffer.Write(chunk, 0, read);
        }

        return (buffer.ToArray(), false);
    }
}
