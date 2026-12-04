using System.Globalization;
using System.Text.Json;
using MediatR;
using Microsoft.AspNetCore.RateLimiting;
using SmartParking.PaymentService.Application;

namespace SmartParking.PaymentService.API;

public static class DiscoveryPriceHosting
{
    public const string Route = "/internal/discovery/prices:read";

    public static void AddDiscoveryPriceReads(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddRateLimiter(options =>
        {
            options.AddConcurrencyLimiter("discovery-prices", limiter =>
            {
                limiter.PermitLimit = 16;
                limiter.QueueLimit = 0;
            });
            options.OnRejected = async (rejection, token) =>
            {
                rejection.HttpContext.Response.Headers.CacheControl = "no-store";
                rejection.HttpContext.Response.Headers.RetryAfter = "1";
                await Error(rejection.HttpContext, 429, "RATE_LIMITED").ExecuteAsync(rejection.HttpContext);
            };
        });
    }

    public static void UseDiscoveryPriceReads(this WebApplication app)
    {
        app.UseRateLimiter();
    }

    public static void MapDiscoveryPriceReads(this WebApplication app)
        => app.MapPost(Route, Handle).RequireAuthorization("DiscoveryPrices").RequireRateLimiting("discovery-prices").ExcludeFromDescription();

    private sealed record WireQuery(DiscoveryPriceSiteScope[] Sites, string VehicleType, string At, string? StartAt, string? EndAt);

    private static async Task<IResult> Handle(HttpContext context, IConfiguration config, IMediator mediator, TimeProvider clock)
    {
        context.Response.Headers.CacheControl = "no-store";
        var request = context.Request;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
        deadline.CancelAfter(TimeSpan.FromSeconds(5));
        var ct = deadline.Token;
        if (!request.IsHttps && !AllowsLocalHttp(context, config))
            return Error(context, 401, "SERVICE_UNAUTHENTICATED");
        if (!request.HasJsonContentType()) return Error(context, 415, "UNSUPPORTED_MEDIA_TYPE");
        const int maxBody = 16 * 1024;
        if (request.ContentLength > maxBody) return Error(context, 413, "PAYLOAD_TOO_LARGE");
        WireQuery? body;
        try
        {
            var buffer = new byte[maxBody + 1];
            var size = await request.Body.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, ct);
            if (size > maxBody) return Error(context, 413, "PAYLOAD_TOO_LARGE");
            body = JsonSerializer.Deserialize<WireQuery>(buffer.AsSpan(0, size), JsonSerializerOptions.Web);
        }
        catch (JsonException) { return Error(context, 400, "VALIDATION_FAILED"); }
        catch (OperationCanceledException) when (!context.RequestAborted.IsCancellationRequested)
        { return Error(context, 504, "DEPENDENCY_TIMEOUT"); }
        if (body == null || !Timestamp(body.At, out var at) || !Timestamp(body.StartAt, out var from)
            || !Timestamp(body.EndAt, out var to) || !at.HasValue)
            return Error(context, 400, "VALIDATION_FAILED");
        try
        {
            var batch = await mediator.Send(new DiscoveryPriceQuery(body.Sites, body.VehicleType, at.Value, from, to), ct);
            return Results.Ok(new { success = true, data = batch, traceId = context.TraceIdentifier });
        }
        catch (DiscoveryPriceFailure e) { return Error(context, e.Status, e.Message); }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested) { throw; }
        catch (OperationCanceledException) { return Error(context, 504, "DEPENDENCY_TIMEOUT"); }
        catch (Exception) { return Error(context, 503, "DEPENDENCY_UNAVAILABLE"); }
    }

    private static bool AllowsLocalHttp(HttpContext context, IConfiguration config)
    {
        if (!context.RequestServices.GetRequiredService<IHostEnvironment>().IsDevelopment() ||
            !config.GetValue<bool>("ReservationIntegration:AllowHttp")) return false;

        var peer = context.Connection.RemoteIpAddress;
        if (peer is null) return false;
        if (peer.IsIPv4MappedToIPv6) peer = peer.MapToIPv4();
        if (System.Net.IPAddress.IsLoopback(peer)) return true;

        // The Development container listens on the private app network. The host
        // publication is loopback-only. Never derive the peer from forwarded headers.
        return Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER") == "true" &&
            context.Connection.LocalPort == 8080 && context.Request.Host.Host == "payment-service" &&
            IsPrivatePeer(peer);
    }

    private static bool IsPrivatePeer(System.Net.IPAddress peer)
    {
        var bytes = peer.GetAddressBytes();
        return bytes.Length == 4 && (bytes[0] == 10 || bytes[0] == 172 && bytes[1] is >= 16 and <= 31 ||
            bytes[0] == 192 && bytes[1] == 168);
    }

    private static bool Timestamp(string? text, out DateTimeOffset? instant)
    {
        instant = null;
        if (text == null) return true;
        if (text.Length is < 20 or > 40 || text[10] != 'T' ||
            !(text.EndsWith('Z') || text[^6] is '+' or '-' && text[^3] == ':') ||
            !DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)) return false;
        instant = parsed.ToUniversalTime();
        return true;
    }

    private static IResult Error(HttpContext context, int status, string code) =>
        Results.Json(new { success = false, code, message = "Discovery price read could not complete.", errors = Array.Empty<object>(), traceId = context.TraceIdentifier }, statusCode: status);
}
