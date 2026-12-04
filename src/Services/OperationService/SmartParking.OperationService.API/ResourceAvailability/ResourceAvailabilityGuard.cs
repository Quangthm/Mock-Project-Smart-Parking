using System.Diagnostics;
using SmartParking.OperationService.API.Middleware;
using SmartParking.OperationService.Application.Discovery;

namespace SmartParking.OperationService.API.ResourceAvailability;

internal sealed class ResourceAvailabilityGuard(RequestDelegate next, ResourceAvailabilityOptions options)
{
    private readonly SemaphoreSlim permits = new(ResourceAvailabilityOptions.Permits);

    internal static Task RecordEntry(HttpContext ctx, RequestDelegate next)
    {
        if (ctx.Request.Method == "POST" && ctx.Request.Path.Value == ResourceAvailabilityEndpoint.Path)
            ctx.Items[typeof(ResourceAvailabilityGuard)] = Stopwatch.GetTimestamp();
        return next(ctx);
    }

    public async Task InvokeAsync(HttpContext ctx)
    {
        if (!ResourceAvailabilityEndpoint.IsSelected(ctx)) { await next(ctx); return; }
        ctx.Response.Headers.CacheControl = "no-store";
        if (!ResourceAvailabilityEndpoint.IsCanonical(ctx)) { await Error(ctx, 400, "VALIDATION_FAILED"); return; }
        if (options.VerificationKey is null) { await Error(ctx, 503, "DEPENDENCY_UNAVAILABLE"); return; }
        if (!permits.Wait(0)) { await Error(ctx, 429, "RATE_LIMITED"); return; }

        var disconnect = ctx.RequestAborted;
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(disconnect);
        ReadOnlyMemory<byte> prepared = default;
        DiscoveryFailure? failure = null;
        try
        {
            var elapsed = Stopwatch.GetElapsedTime((long)ctx.Items[typeof(ResourceAvailabilityGuard)]!);
            var remaining = ResourceAvailabilityOptions.Deadline - elapsed;
            if (remaining <= TimeSpan.Zero) throw new DiscoveryFailure(504, "DEPENDENCY_TIMEOUT");
            budget.CancelAfter(remaining);
            ctx.RequestAborted = budget.Token;
            await next(ctx);
            budget.Token.ThrowIfCancellationRequested();
            if (ctx.Items.TryGetValue(typeof(ResourceAvailabilityResponseWriter), out var value))
                prepared = (ReadOnlyMemory<byte>)value!;
        }
        catch (OperationCanceledException) when (disconnect.IsCancellationRequested) { return; }
        catch (OperationCanceledException) when (budget.IsCancellationRequested) { failure = new(504, "DEPENDENCY_TIMEOUT"); }
        catch (DiscoveryFailure ex) { failure = ex; }
        catch (BadHttpRequestException ex) when (ex.StatusCode == 413) { failure = new(413, "REQUEST_TOO_LARGE"); }
        catch (Exception) { failure = DiscoveryFailure.Unavailable(); }
        finally { ctx.RequestAborted = disconnect; permits.Release(); }

        if (disconnect.IsCancellationRequested) return;
        if (failure is not null) { await Error(ctx, failure.Status, failure.Code); return; }
        if (prepared.IsEmpty) return; // The named auth scheme wrote its challenge or forbid response.
        ctx.Response.ContentType = "application/json; charset=utf-8";
        ctx.Response.ContentLength = prepared.Length;
        await ctx.Response.Body.WriteAsync(prepared, disconnect);
    }

    private static Task Error(HttpContext ctx, int status, string code) =>
        ApiErrors.WriteAsync(ctx, status, code, "The resource availability request could not be completed.",
            errors: Array.Empty<string>(), ct: ctx.RequestAborted);
}
