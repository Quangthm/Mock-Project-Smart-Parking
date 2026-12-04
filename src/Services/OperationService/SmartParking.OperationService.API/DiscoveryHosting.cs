using System.Globalization;
using MediatR;
using Microsoft.AspNetCore.DataProtection;
using SmartParking.OperationService.Application.Discovery;
using SmartParking.OperationService.Infrastructure.Clients;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace SmartParking.OperationService.API;

public static class DiscoveryHosting
{
    private static Uri Origin(WebApplicationBuilder builder, string? value, string service, int hostPort)
    {
        if (Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.UserInfo.Length == 0 &&
            uri.PathAndQuery == "/" && uri.Fragment.Length == 0 && (uri.Scheme == "https" ||
            uri.Scheme == "http" && builder.Environment.IsDevelopment() &&
            builder.Configuration.GetValue<bool>("ReservationIntegration:AllowHttp") &&
            (uri.IsLoopback && uri.Port == hostPort || uri.Host == service && uri.Port == 8080))) return uri;
        throw new InvalidOperationException($"Configure a trusted {service} origin.");
    }

    public static void AddParkingSearch(this WebApplicationBuilder builder)
    {
        builder.Services.AddDataProtection();
        var settings = builder.Configuration.GetSection("Discovery");
        var origins = new DiscoveryOrigins(
            Origin(builder, builder.Configuration["Services:Facility"] ?? builder.Configuration["Services:Parking"], "facility-service", 5045),
            Origin(builder, builder.Configuration["Services:Payment"], "payment-service", 5065));
        var age = settings.GetValue<int?>("MaxAgeSeconds") ?? (builder.Environment.IsDevelopment() ? 60 : 0);
        var skew = settings.GetValue<int?>("ClockSkewSeconds") ?? (builder.Environment.IsDevelopment() ? 5 : -1);
        if (age is <= 0 or > 3600 || skew is < 0 or > 60) throw new InvalidOperationException("Configure valid Discovery freshness settings.");
        builder.Services.AddSingleton(origins);
        builder.Services.AddSingleton(new DiscoveryPolicy(TimeSpan.FromSeconds(age), TimeSpan.FromSeconds(skew)));
        builder.Services.AddSingleton<IDiscoveryCursors, DiscoveryCursors>();
        builder.Services.AddScoped<IDiscoveryOwners, DiscoveryOwners>();
        foreach (var name in new[] { "discovery-facility", "discovery-payment" })
            builder.Services.AddHttpClient(name).RemoveAllLoggers().ConfigurePrimaryHttpMessageHandler(() =>
                new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false, ActivityHeadersPropagator = null });
        // Hosting.Diagnostics logs the raw query on request start/finish before endpoint middleware.
        // Suppress this message category so anonymous search origins and cursors stay out of application logs.
        builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
        builder.Services.AddRateLimiter(options =>
        {
            options.AddConcurrencyLimiter("parking-search", limits =>
            {
                limits.PermitLimit = 16;
                limits.QueueLimit = 0;
            });
            options.OnRejected = async (rejection, ct) =>
            {
                var ctx = rejection.HttpContext;
                ctx.Response.Headers.CacheControl = "no-store";
                ctx.Response.Headers.RetryAfter = "1";
                await Error(ctx, 429, "RATE_LIMITED").ExecuteAsync(ctx);
            };
        });
    }
    public static void MapParkingSearch(this WebApplication app)
    {
        app.UseWhen(ctx => ctx.Request.Path.StartsWithSegments("/api/parking-search"), branch =>
        {
            branch.Use(async (ctx, next) => { ctx.Response.Headers.CacheControl = "no-store"; await next(ctx); });
            branch.UseStatusCodePages(async status =>
            {
                var ctx = status.HttpContext;
                await Error(ctx, ctx.Response.StatusCode, ctx.Response.StatusCode == 404
                    ? "RESOURCE_NOT_FOUND" : "VALIDATION_FAILED").ExecuteAsync(ctx);
            });
        });
        app.UseRateLimiter();
        app.MapGet("/api/parking-search", async (HttpContext ctx, IMediator mediator) =>
        {
            ctx.Response.Headers.CacheControl = "no-store";
            var query = Parse(ctx.Request);
            var data = await mediator.Send(query, ctx.RequestAborted);
            return Results.Json(new { success = true, data, traceId = ctx.TraceIdentifier });
        }).AllowAnonymous().RequireRateLimiting("parking-search");
    }
    private static IResult Error(HttpContext ctx, int status, string code) => Results.Json(new
        { success = false, code, message = "Parking search could not be completed.", errors = Array.Empty<object>(), traceId = ctx.TraceIdentifier },
        statusCode: status);

    private static SearchParking Parse(HttpRequest request)
    {
        if (request.ContentLength > 0 || request.Headers.TransferEncoding.Count != 0) throw DiscoveryFailure.Invalid();
        string? Get(string key) => !request.Query.TryGetValue(key, out var values) ? null :
            values.Count == 1 && !string.IsNullOrWhiteSpace(values[0]) ? values[0] : throw DiscoveryFailure.Invalid();
        string? Keyword() => !request.Query.TryGetValue("keyword", out var values) ? null :
            values.Count == 1 ? values[0] : throw DiscoveryFailure.Invalid();
        double Number(string key, double? fallback = null) => Get(key) is not string value
            ? fallback ?? throw DiscoveryFailure.Invalid() : double.TryParse(value, NumberStyles.Float,
                CultureInfo.InvariantCulture, out var number) ? number : throw DiscoveryFailure.Invalid();
        long? Money(string key) => Get(key) is not string value ? null :
            long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : throw DiscoveryFailure.Invalid();
        DateTimeOffset? Time(string key)
        {
            if (Get(key) is not string raw) return null;
            if (!raw.Contains('T') || !(raw.EndsWith('Z') || raw.Length > 6 && raw[^6] is '+' or '-' && raw[^3] == ':') ||
                !DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.None, out var result)) throw DiscoveryFailure.Invalid();
            return result.ToUniversalTime();
        }
        var flag = Get("availableOnly") is not string rawFlag ? false :
            bool.TryParse(rawFlag, out var b) ? b : throw DiscoveryFailure.Invalid();
        var limit = Get("limit") is not string rawLimit ? 20 :
            int.TryParse(rawLimit, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : throw DiscoveryFailure.Invalid();
        return new(new(Number("lat"), Number("lon"), Get("vehicleType") ?? throw DiscoveryFailure.Invalid(),
            Number("radiusKm", 5), Get("lotType"), flag, Time("startAt"), Time("endAt"), Get("timeZone") ?? "Asia/Ho_Chi_Minh",
            Money("minTotalVnd"), Money("maxTotalVnd"), limit, Keyword(), Get("sort") ?? "distance"), Get("cursor"));
    }
}
