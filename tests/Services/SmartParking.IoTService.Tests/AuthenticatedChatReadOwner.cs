using System.Diagnostics.Metrics;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.IdentityModel.Tokens;
using SmartParking.IoTService.API;
using SmartParking.IoTService.API.Authentication;
using SmartParking.IoTService.Application.Assistant.Chat;
using SmartParking.IoTService.Application.Assistant.Guest;
using SmartParking.IoTService.Application.Assistant.Knowledge;
using SmartParking.IoTService.Application.Assistant.Management;
using SmartParking.IoTService.Infrastructure.Assistant.Guest;

namespace SmartParking.IoTService.Tests;

internal sealed class AuthenticatedChatReadOwner : HttpMessageHandler
{
    public int Status = 200, Calls; public bool Block; public string? Mode;
    public Guid Vehicle = Guid.NewGuid(), Reservation = Guid.NewGuid(), Site = Guid.NewGuid();
    public List<Uri> Paths = []; public List<Guid> Accounts = [];
    public TaskCompletionSource Entered = new(TaskCreationOptions.RunContinuationsAsynchronously), Release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        Calls++; Paths.Add(request.RequestUri!);
        Assert.Equal(HttpMethod.Get, request.Method); Assert.Null(request.Content);
        Assert.Equal("https", request.RequestUri!.Scheme);
        Assert.DoesNotContain(request.Headers, h => h.Key.StartsWith("X-", StringComparison.OrdinalIgnoreCase));
        if (request.RequestUri.AbsolutePath == "/api/parking-search")
        {
            Assert.Null(request.Headers.Authorization);
            Assert.Equal("synthetic-search.invalid", request.RequestUri.Host);
            Entered.TrySetResult();
            if (Block) await Release.Task.WaitAsync(ct);
            if (Mode == "timeout") throw new TaskCanceledException();
            if (Mode == "malformed") return new(HttpStatusCode.OK) { Content = new StringContent("{\"success\":true,\"data\":{}}") };
            if (Status != 200) return new((HttpStatusCode)Status);
            var now = DateTimeOffset.UtcNow;
            var kind = request.RequestUri.Query.Contains("startAt=", StringComparison.Ordinal) ? "interval" : "current";
            var row = new ParkingSummary(Site, "Synthetic lot", "Synthetic address", 10m, 105m,
                40, "outdoor", ["CAR"], new(kind, null, null, "unknown"), null,
                new(now, null, now), new(new("fresh", null), new("unknown", "unknown"), new("unknown", "not_configured")));
            var next = request.RequestUri.Query.Contains("cursor=", StringComparison.Ordinal);
            return new(HttpStatusCode.OK) { Content = JsonContent.Create(new { success = true,
                data = new ParkingSearchPage(next ? [] : [row], next ? null : "opaque-test-page", now) }) };
        }
        var token = request.Headers.Authorization!.Parameter!;
        using var payload = JsonDocument.Parse(Base64UrlEncoder.DecodeBytes(token.Split('.')[1]));
        Accounts.Add(payload.RootElement.GetProperty("account_id").GetGuid());
        Entered.TrySetResult(); if (Block) await Release.Task.WaitAsync(ct);
        if (Mode == "timeout") throw new TaskCanceledException();
        if (Mode == "deadline") await Task.Delay(Timeout.InfiniteTimeSpan, ct);
        if (Mode == "malformed") return new(HttpStatusCode.OK) { Content = new StringContent("{\"success\":true,\"data\":{}}") };
        if (Status != 200) return new((HttpStatusCode)Status) { Content = new StringContent("PRIVATE_UPSTREAM") };
        object data;
        if (request.RequestUri.AbsolutePath == "/api/vehicles")
        {
            data = Mode == "empty-vehicles" ? Array.Empty<object>()
                : new[] { new { id = Vehicle, vehicleType = "CAR", rawPlate = "SYNTHETIC-PLATE", accountId = Guid.NewGuid(), imageReference = "PRIVATE_IMAGE" } };
        }
        else
        {
            var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(request.RequestUri.Query);
            var start = query.ContainsKey("from") ? DateTimeOffset.Parse(query["from"].ToString()).AddHours(1) : DateTimeOffset.UtcNow;
            var created = DateTimeOffset.Parse("2026-01-01T00:00:00Z");
            var rows = Enumerable.Range(0, 20).Select(i => new {
                reservationId = i == 0 ? Reservation : Guid.Parse($"11111111-1111-4111-8111-{i:D12}"), siteId = Site,
                vehicle = new { vehicleType = "CAR", displayLabel = "SYNTHETIC-PLATE" }, start, end = start.AddHours(1),
                state = "CONFIRMED", createdAt = created.AddMinutes(-i)
            }).ToArray();
            data = request.RequestUri.AbsolutePath.EndsWith(Reservation.ToString()) ? (object)rows[0]
                : query.ContainsKey("beforeId") ? Array.Empty<object>() : rows;

        }
        return new(HttpStatusCode.OK) { Content = JsonContent.Create(new { success = true, data }) };
    }
}
