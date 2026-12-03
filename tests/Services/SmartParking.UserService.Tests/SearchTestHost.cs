using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Hosting;
using SmartParking.OperationService.API;
using SmartParking.OperationService.Application.Discovery;
using SmartParking.OperationService.Domain;

namespace SmartParking.UserService.Tests;

internal sealed class SearchTestHost : IAsyncDisposable
{
    public const string Secret = "SYNTHETIC-PAYMENT-KEY-TEST-ONLY-0123456";
    public SearchTestClock Clock = new();
    public SearchTestOwners Owners = null!;
    public SearchTestCapacity? CapacitySource;
    public SearchTestLogs Logs = new();
    public HttpClient Client = null!;
    private WebApplication app = null!;
    public static async Task<SearchTestHost> Start(bool enabled = true, string? capacityMode = null, bool ephemeralProtection = true, bool validateServices = false, string? operationsConnection = null)
    {
        var f = new SearchTestHost();
        f.Clock.UseSystemTime = operationsConnection is not null;
        f.Owners = new(f.Clock, capacityMode);
        using var rsa = System.Security.Cryptography.RSA.Create(2048);
        f.app = OperationHost.Build([], b =>
        {
            if (validateServices) b.Host.UseDefaultServiceProvider(options =>
            {
                options.ValidateOnBuild = true;
                options.ValidateScopes = true;
            });
            b.Configuration.Sources.Clear();
            b.Configuration.AddInMemoryCollection(new Dictionary<string,string?> {
                ["Services:Key"] = new('k', 32), ["ConnectionStrings:Reservation"] = operationsConnection ?? "Host=synthetic.invalid;Database=synthetic",
                ["ReservationIntegration:OperationsPrivateKeyPem"] = rsa.ExportRSAPrivateKeyPem(),
                ["Discovery:Enabled"] = enabled.ToString(), ["Services:Parking"] = "https://facility.invalid",
                ["Services:Payment"] = "https://payment.invalid", ["ReservationAdmission:BrokerUser"] = "synthetic", ["ReservationAdmission:BrokerPassword"] = "synthetic",
                ["JwtValidation:Issuer"] = "synthetic", ["JwtValidation:Audience"] = "synthetic",
                ["JwtValidation:JwksUri"] = "https://user.invalid/jwks",
                ["Discovery:MaxAgeSeconds"] = "60", ["Discovery:ClockSkewSeconds"] = "1"
            });
            b.WebHost.UseTestServer();
            b.Services.AddSingleton<TimeProvider>(f.Clock);
            if (operationsConnection is null)
            {
                f.CapacitySource = new SearchTestCapacity(f.Clock, capacityMode ?? "default") { TestTenant = f.Owners.ProtectionTenant };
                b.Host.ConfigureContainer<IServiceCollection>((_, services) => services.AddSingleton<IDiscoveryCapacityBatchReader>(f.CapacitySource));
            }
            b.Host.ConfigureContainer<IServiceCollection>((_, services) =>
            {
                foreach (var hosted in services.Where(x => x.ServiceType == typeof(IHostedService) &&
                    x.ImplementationType?.FullName != "Microsoft.AspNetCore.Hosting.GenericWebHostService").ToArray()) services.Remove(hosted);
            });
            if (ephemeralProtection) b.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
            b.Logging.AddProvider(f.Logs);
            foreach (var name in new[] { "discovery-facility", "discovery-payment" })
                b.Services.PostConfigure<HttpClientFactoryOptions>(name, o => o.HttpMessageHandlerBuilderActions.Add(x => x.PrimaryHandler = f.Owners));
        });
        await f.app.StartAsync();
        f.Client = f.app.GetTestClient();
        f.Client.DefaultRequestHeaders.Authorization = new("Bearer", "SYNTHETIC-DRIVER");
        f.Client.DefaultRequestHeaders.Add("X-Account-Id", Guid.NewGuid().ToString());
        return f;
    }
    public async Task<JsonElement> Data(string path)
    {
        using var res = await Client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("no-store", res.Headers.CacheControl?.ToString());
        return (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").Clone();
    }
    public DiscoveryCursor ReadCursor(string cursor) => app.Services.GetRequiredService<IDiscoveryCursors>().Decode(cursor);

    public static void AssertAvailability(JsonElement item, string kind, int? exact, int? minimum, string quality,
        DateTimeOffset? asOf, string? reason, DateTimeOffset? operations)
    {
        var value = item.GetProperty("availability");
        Assert.Equal(6, value.EnumerateObject().Count());
        Assert.Equal(kind, value.GetProperty("kind").GetString());
        Assert.Equal(exact, value.GetProperty("availableCount").Deserialize<int?>());
        Assert.Equal(minimum, value.GetProperty("minimumAvailableCount").Deserialize<int?>());
        Assert.Equal(quality, value.GetProperty("countQuality").GetString());
        Assert.Equal(asOf, value.GetProperty("asOf").Deserialize<DateTimeOffset?>());
        Assert.Equal(reason, value.GetProperty("reason").GetString());
        Assert.Equal(operations, item.GetProperty("sourceAsOf").GetProperty("operations").Deserialize<DateTimeOffset?>());
        var status = item.GetProperty("fieldStatus").GetProperty("availability");
        Assert.Equal(reason is null or "closed" ? "fresh" : reason, status.GetProperty("freshness").GetString());
        Assert.Equal(reason == "closed" ? null : reason, status.GetProperty("reason").GetString());
    }

    public string ProtectAsV2(string cursor) => app.Services.GetRequiredService<IDataProtectionProvider>()
        .CreateProtector("Operations.PublicDiscovery.Cursor.v2").Protect(JsonSerializer.Serialize(ReadCursor(cursor)));

    public async Task Error(string path, int status, string? code = null)
    {
        using var res = await Client.GetAsync(path);
        Assert.Equal(status, (int)res.StatusCode);
        Assert.Equal("no-store", res.Headers.CacheControl?.ToString());
        var root = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(root.GetProperty("success").GetBoolean());
        if (code is not null) Assert.Equal(code, root.GetProperty("code").GetString());
        Assert.False(root.TryGetProperty("data", out _));
        Assert.DoesNotContain("PRIVATE-UPSTREAM-BODY", root.ToString());
    }
    public async ValueTask DisposeAsync() { Client.Dispose(); await app.DisposeAsync(); }
}
