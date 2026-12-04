using System.IO.Pipelines;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.IdentityModel.Tokens;
using static SmartParking.OperationService.Tests.PrivateDiscovery.ResourceAvailabilityTestHost;

namespace SmartParking.OperationService.Tests.PrivateDiscovery;

public sealed class ResourceAvailabilityHttpTests
{
    internal static async Task Error(HttpResponseMessage response, int status, string code)
    {
        using (response)
        {
            Assert.Equal(status, (int)response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
            var json = (await response.Content.ReadFromJsonAsync<JsonObject>())!;
            Assert.Equal(new[] { "code","errors","message","success","traceId" }, json.Select(p => p.Key).Order(StringComparer.Ordinal));
            Assert.False((bool)json["success"]!);
            Assert.Equal(code, (string?)json["code"]);
            Assert.Empty(json["errors"]!.AsArray());
            Assert.NotEmpty((string)json["traceId"]!);
        }
    }

    [Theory]
    [InlineData(null, "public")]
    [InlineData(true, "missing")]
    [InlineData(true, "invalid")]
    [InlineData(true, "private")]
    public async Task UnavailableTrustOnlyDisablesPrivateRoute(bool? enabled, string key)
    {
        await using var host = await Start(enabled, key);
        await Error(await host.Send(Request()), 503, "DEPENDENCY_UNAVAILABLE");
        Assert.Equal(HttpStatusCode.OK, (await host.Client.GetAsync("/health")).StatusCode);
        Assert.Equal(0, host.Calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DedicatedAuthenticationAndScopePrecedeReading(bool consumer)
    {
        await using var host = await Start(consumer: consumer);
        var body = Request().ToJsonString();
        using var other = RSA.Create(2048);
        var invalid = new string?[] { null, host.Token(p => p["iss"] = "SmartParking.UserService"), host.Token(p => p["sub"] = "other"),
            host.Token(p => p["sender"] = "other"), host.Token(p => p["aud"] = "other"), host.Token(p => p["aud"] = new[] { Operations, "other" }),
            host.Token(otherKey: other), host.Token(algorithm: SecurityAlgorithms.RsaSha384),
            host.Token(p => { p["iat"] = DateTimeOffset.UtcNow.AddMinutes(-5).ToUnixTimeSeconds(); p["nbf"] = p["iat"]; p["exp"] = (long)p["iat"] + 45; }),
            host.Token(p => p["exp"] = (long)p["iat"] + 61), host.Token(p => p.Remove("iat")),
            host.Token(p => p.Remove("tenantId")), host.Token(p => p["siteId"] = new[] { Site.ToString(), Tenant.ToString() }),
            host.Token(p => p["siteId"] = Guid.Empty.ToString()) };
        host.Client.DefaultRequestHeaders.Add("X-Service-Key", new string('k', 32));
        foreach (var token in invalid) await Error(await host.SendRaw(body, token), 401, "UNAUTHENTICATED");
        foreach (var token in new[] { host.Token(p => p.Remove("permission")), host.Token(p => p["permission"] = "other"),
            host.Token(p => p["tenantId"] = Guid.NewGuid().ToString()), host.Token(p => p["siteId"] = Guid.NewGuid().ToString()) })
            await Error(await host.SendRaw(body, token), 403, "FORBIDDEN");
        Assert.Equal(0, host.Calls);
        Assert.Equal(HttpStatusCode.OK, (await host.Send(Request())).StatusCode);
        Assert.Equal(1, host.Calls);
        Assert.Equal(0, host.JwksCalls);
    }

    [Fact]
    public async Task RoutingKeepsAliasesSeparateAndExistingRoutesReachable()
    {
        await using var host = await Start();
        var body = Request().ToJsonString();
        foreach (var path in new[] { Route + "/", Route.ToUpperInvariant(), Route + "?alias=1" })
            await Error(await host.SendRaw(body, host.Token(), path), 400, "VALIDATION_FAILED");
        Assert.False((await host.SendRaw(body, host.Token(), method: HttpMethod.Get)).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.SendRaw(body, host.Token(), "/internal/discovery/other")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.Client.PostAsync("/internal/pass-plans/validate-and-freeze", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.Client.GetAsync($"/api/v1/lots/{Site}/pass-plans")).StatusCode);
        // A missing credential is challenged without contacting JWKS.
        using var anonymous = await host.Client.PostAsync($"/ws/parking-lots/{Site}/layout/negotiate?negotiateVersion=1", null);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(0, host.JwksCalls);

        // The controlled JWKS handler is unavailable when a bearer token requires validation.
        host.Client.DefaultRequestHeaders.Authorization = new("Bearer", host.Token());
        using var negotiation = await host.Client.PostAsync($"/ws/parking-lots/{Site}/layout/negotiate?negotiateVersion=1", null);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, negotiation.StatusCode);
        var negotiationError = await negotiation.Content.ReadFromJsonAsync<JsonObject>();
        Assert.Equal("AUTHENTICATION_KEYS_UNAVAILABLE", (string?)negotiationError!["code"]);
        Assert.True(host.JwksCalls > 0);
        Assert.Equal(0, host.Calls);
    }

    [Fact]
    public async Task ActualInputBytesAreBoundedWithAndWithoutDeclaredLength()
    {
        await using var host = await Start();
        var input = new byte[1024 * 1024 + 1];
        foreach (var declared in new[] { false, true })
        {
            var context = await host.App.GetTestServer().SendAsync(ctx =>
            {
                ctx.Request.Method = "POST"; ctx.Request.Path = Route; ctx.Request.ContentType = "application/json";
                ctx.Request.Headers.Authorization = "Bearer " + host.Token();
                ctx.Request.Body = new MemoryStream(input);
                if (declared) ctx.Request.ContentLength = input.Length;
                else ctx.Request.Headers.TransferEncoding = "chunked";
            });
            Assert.Equal(413, context.Response.StatusCode);
        }
        var body = Request().ToJsonString();
        Assert.Equal(HttpStatusCode.OK, (await host.SendRaw(body.PadRight(1024 * 1024), host.Token())).StatusCode);
        Assert.Equal(1, host.Calls);
    }

    [Fact]
    public async Task AdmissionAgeIsCheckedOnce()
    {
        await using var host = await Start();
        foreach (var seconds in new[] { 0, 30, -5 })
        {
            var body = Request();
            body["structuralObservedAt"] = At.AddSeconds(-seconds).UtcDateTime;
            Assert.Equal(HttpStatusCode.OK, (await host.Send(body)).StatusCode);
        }
        var stale = Request();
        stale["structuralObservedAt"] = At.AddSeconds(-30).AddTicks(-1).UtcDateTime;
        await Error(await host.Send(stale), 504, "DEPENDENCY_TIMEOUT");
        stale["structuralObservedAt"] = At.AddSeconds(5).AddTicks(1).UtcDateTime;
        await Error(await host.Send(stale), 400, "VALIDATION_FAILED");
        Assert.Equal(3, host.Calls);
        host.BeforeResult = _ => { host.Clock.Now = At.AddMinutes(1); return Task.CompletedTask; };
        Assert.Equal(HttpStatusCode.OK, (await host.Send(Request())).StatusCode);
        Assert.Equal(4, host.Calls);
    }

    [Fact]
    public async Task OverloadAndCancelledRetrievalReleaseAllPermits()
    {
        await using var host = await Start();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        host.BeforeResult = ct =>
        {
            if (Volatile.Read(ref host.Calls) == 16) entered.TrySetResult();
            return release.Task.WaitAsync(ct);
        };
        using var disconnect = new CancellationTokenSource();
        var body = Request().ToJsonString();
        var token = host.Token();
        var held = Enumerable.Range(0, 16).Select(_ => host.SendRaw(body, token, ct: disconnect.Token)).ToArray();
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await Error(await host.SendRaw(body, token), 429, "RATE_LIMITED");
            Assert.Equal(16, host.Calls);
            disconnect.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Task.WhenAll(held));
        }
        finally { release.TrySetResult(); }
        host.BeforeResult = null;
        Assert.Equal(HttpStatusCode.OK, (await host.Send(Request())).StatusCode);
    }

    [Fact]
    public async Task DeadlinesInterruptBodyAndReaderAndAllowASubsequentRead()
    {
        await using var host = await Start();
        var pipe = new Pipe();
        try
        {
            var ctx = await host.App.GetTestServer().SendAsync(context =>
            {
                context.Request.Path = Route; context.Request.Method = "POST"; context.Request.ContentType = "application/json";
                context.Request.Headers.Authorization = "Bearer " + host.Token(); context.Request.Body = pipe.Reader.AsStream();
            });
            Assert.Equal(504, ctx.Response.StatusCode);
            Assert.Equal(0, host.Calls);
        }
        finally { await pipe.Writer.CompleteAsync(); await pipe.Reader.CompleteAsync(); }
        host.BeforeResult = ct => Task.Delay(Timeout.Infinite, ct);
        await Error(await host.Send(Request()), 504, "DEPENDENCY_TIMEOUT");
        Assert.Equal(1, host.Calls);
        host.BeforeResult = null;
        Assert.Equal(HttpStatusCode.OK, (await host.Send(Request())).StatusCode);
    }
}
