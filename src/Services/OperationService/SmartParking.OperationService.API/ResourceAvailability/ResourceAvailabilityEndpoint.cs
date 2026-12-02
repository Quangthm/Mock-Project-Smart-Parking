using System.Text.Json;
using MediatR;
using Microsoft.AspNetCore.Http.Features;
using SmartParking.OperationService.API.Authentication;
using SmartParking.OperationService.Application.Discovery;

namespace SmartParking.OperationService.API.ResourceAvailability;

internal sealed class ResourceAvailabilityEndpoint
{
    internal const string Path = "/internal/discovery/v1/resource-availability:read";
    internal static bool IsSelected(HttpContext ctx) => ctx.GetEndpoint()?.Metadata.GetMetadata<ResourceAvailabilityEndpoint>() is not null;
    internal static bool IsCanonical(HttpContext ctx)
    {
        if (!IsSelected(ctx) || ctx.Request.Method != "POST" || ctx.Request.PathBase.HasValue ||
            ctx.Request.QueryString.HasValue || ctx.Request.Path.Value != Path) return false;
        var raw = ctx.Features.Get<IHttpRequestFeature>()?.RawTarget;
        return string.IsNullOrEmpty(raw) || raw == Path;
    }

    internal static void Map(WebApplication app) => app.MapPost(Path, HandleAsync)
        .WithMetadata(new ResourceAvailabilityEndpoint()).RequireAuthorization(FacilityDiscoveryAuthentication.Policy);

    private static async Task HandleAsync(HttpContext ctx, ISender sender, ResourceAvailabilityOptions options)
    {
        var ct = ctx.RequestAborted;
        ReadResourceAvailability query;
        try { query = await ResourceAvailabilityRequestReader.ReadAsync(ctx.Request, options, ct); }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw DiscoveryFailure.Invalid();
        }
        if (!Guid.TryParse(ctx.User.FindFirst("tenantId")?.Value, out var tenant) || tenant != query.Scope.TenantId ||
            !Guid.TryParse(ctx.User.FindFirst("siteId")?.Value, out var site) || site != query.Scope.SiteId)
            throw new DiscoveryFailure(403, "FORBIDDEN");

        var result = await sender.Send(query, ct);
        ctx.Items[typeof(ResourceAvailabilityResponseWriter)] = ResourceAvailabilityResponseWriter.Prepare(
            query, result, Middleware.ApiErrors.Correlation(ctx), options.ResponseLimit, ct);
    }
}
