using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using SmartParking.OperationService.API;
using SmartParking.OperationService.Application.Discovery;
using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.OperationService.Tests.PrivateDiscovery;

internal sealed class ResourceAvailabilityTestHost : IDiscoveryCapacityBatchReader, IAsyncDisposable
{
    public Task<Dictionary<Guid, Guid>> ReadActiveTenantsAsync(Guid[] ids, CancellationToken ct) =>
        throw new NotSupportedException();

    public Task<DiscoveryCapacityResult> ReadCurrentForGuardedScanAsync(DiscoveryCapacityScope scope, string plate, CancellationToken ct) =>
        throw new NotSupportedException("This fixture exercises discovery reads only.");
    internal const string Route = "/internal/discovery/v1/resource-availability:read";
    internal const string Facility = "SmartParking.FacilityService";
    internal const string Operations = "SmartParking.OperationService";
    internal const string Capability = "discovery:resource-availability:read";
    internal static readonly Guid Tenant = Guid.Parse("10000000-0000-0000-0000-000000000001");
    internal static readonly Guid Site = Guid.Parse("20000000-0000-0000-0000-000000000001");
    internal static readonly Guid Version = Guid.Parse("30000000-0000-0000-0000-000000000001");
    internal static readonly DateTimeOffset At = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);
    private readonly RSA rsa = RSA.Create(2048);
    private readonly string keyPath = Path.Combine(Path.GetTempPath(), $"spark272-test-{Guid.NewGuid():N}.pem");
    internal readonly AdmissionTestClock Clock = new(At);
    internal WebApplication App { get; private set; } = null!;
    internal HttpClient Client { get; private set; } = null!;
    internal int Calls;
    internal int JwksCalls;
    internal Func<CancellationToken, Task>? BeforeResult;
    internal Func<DiscoveryCapacityResult, DiscoveryCapacityResult>? ChangeResult;
    internal int ResultCount = 1;
    internal bool OccupiedMotorcycle = true;
    internal bool FullRows;
    internal DiscoveryCapacityScope? LastScope;
    internal string? LastCategory;
    internal DateTimeOffset? LastPoint;
    internal ReservationInterval? LastStay;

    internal static async Task<ResourceAvailabilityTestHost> Start(bool? enabled = true, string trust = "public",
        bool consumer = false, int? responseLimit = null)
    {
        var host = new ResourceAvailabilityTestHost();
        try
        {
            if (trust != "missing") await File.WriteAllTextAsync(host.keyPath, trust switch
            {
                "public" => host.rsa.ExportSubjectPublicKeyInfoPem(), "private" => host.rsa.ExportPkcs8PrivateKeyPem(), _ => "invalid"
            });
            host.App = OperationHost.Build(["--environment", "Testing"], builder =>
            {
                builder.Configuration.Sources.Clear();
                builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Services:Key"] = new('k', 32), ["ConnectionStrings:Reservation"] = "Host=unused.invalid;Database=unused",
                    ["Discovery:ResourceAvailability:Enabled"] = enabled?.ToString(),
                    ["Discovery:ResourceAvailability:FacilityPublicKeyPath"] = host.keyPath,
                    ["Discovery:ResourceAvailability:MaxResponseBytes"] = responseLimit?.ToString(),
                    ["JwtValidation:JwksUri"] = consumer ? "https://unused.invalid/jwks" : "https://user.invalid/jwks",
                    ["Services:Parking"] = "https://facility.invalid", ["Services:Payment"] = "https://payment.invalid",
                    ["Discovery:MaxAgeSeconds"] = "60", ["Discovery:ClockSkewSeconds"] = "5",
                    ["ReservationAdmission:BrokerUser"] = "fixture", ["ReservationAdmission:BrokerPassword"] = "fixture",
                    ["ReservationIntegration:OperationsPrivateKeyPem"] = host.rsa.ExportPkcs8PrivateKeyPem(),
                    ["JwtValidation:Issuer"] = "SmartParking.UserService", ["JwtValidation:Audience"] = "SmartParking"
                });
                builder.Logging.ClearProviders();
                builder.WebHost.UseTestServer();
                builder.Host.ConfigureContainer<IServiceCollection>((_, services) =>
                {
                    foreach (var descriptor in services.Where(s => s.ServiceType == typeof(Microsoft.Extensions.Hosting.IHostedService)
                        && s.ImplementationType?.FullName != "Microsoft.AspNetCore.Hosting.GenericWebHostService").ToArray())
                        services.Remove(descriptor);
                    services.AddSingleton<IDiscoveryCapacityBatchReader>(host);
                    services.AddSingleton<TimeProvider>(host.Clock);
                    services.PostConfigure<HttpClientFactoryOptions>("SmartParking.Jwks", o => o.HttpMessageHandlerBuilderActions.Add(b =>
                        b.PrimaryHandler = new StubHttpMessageHandler(_ =>
                        {
                            Interlocked.Increment(ref host.JwksCalls);
                            return new(HttpStatusCode.ServiceUnavailable);
                        })));
                });
            });
            await host.App.StartAsync();
            host.Client = host.App.GetTestClient();
            return host;
        }
        catch { await host.DisposeAsync(); throw; }
    }

    internal string Token(Action<JwtPayload>? change = null, RSA? otherKey = null, string algorithm = SecurityAlgorithms.RsaSha256)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var payload = new JwtPayload { ["iss"] = Facility, ["sub"] = Facility, ["sender"] = Facility, ["aud"] = Operations,
            ["permission"] = Capability, ["tenantId"] = Tenant.ToString(), ["siteId"] = Site.ToString(),
            ["iat"] = now, ["nbf"] = now, ["exp"] = now + 60 };
        change?.Invoke(payload);
        var key = new RsaSecurityKey(otherKey ?? rsa) { CryptoProviderFactory = new() { CacheSignatureProviders = false } };
        return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(new JwtHeader(new SigningCredentials(key, algorithm)), payload));
    }

    internal static Guid Slot(int n) => new(n, 0, 0, new byte[8]);
    internal static JsonObject Request(int cars = 5, bool motorcycle = true)
    {
        var registered = new JsonArray();
        var visible = new JsonArray();
        for (var i = 1; i <= cars; i++)
        {
            registered.Add(new JsonObject { ["slotId"] = Slot(i), ["eligibleAtPoint"] = true, ["eligibleThroughoutStay"] = null, ["fixedBackup"] = false });
            visible.Add(new JsonObject { ["slotId"] = Slot(i), ["vehicleType"] = "CAR", ["eligible"] = true, ["fixedBackup"] = false });
        }
        if (motorcycle) visible.Add(new JsonObject { ["slotId"] = Slot(cars + 1), ["vehicleType"] = "MOTORCYCLE", ["eligible"] = false, ["fixedBackup"] = false });
        return new()
        {
            ["binding"] = new JsonObject { ["tenantId"] = Tenant, ["siteId"] = Site, ["configurationVersion"] = Version,
                ["modelAssetRevision"] = "asset-17", ["registeredMappingRevision"] = "map-42", ["category"] = "CAR",
                ["evaluation"] = new JsonObject { ["mode"] = "current" } },
            ["structuralObservedAt"] = At.UtcDateTime, ["registered"] = new JsonObject { ["pointComplete"] = true, ["stayComplete"] = false, ["resources"] = registered },
            ["visible"] = new JsonObject { ["complete"] = true, ["resources"] = visible }
        };
    }

    internal Task<HttpResponseMessage> Send(JsonObject body, CancellationToken ct = default) =>
        SendRaw(body.ToJsonString(), Token(), ct: ct);

    internal async Task<HttpResponseMessage> SendRaw(string body, string? token, string path = Route, HttpMethod? method = null,
        CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(method ?? HttpMethod.Post, path) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await Client.SendAsync(request, ct);
    }

    public async Task<IReadOnlyList<DiscoveryCapacityResult>> ReadAsync(IReadOnlyList<DiscoveryCapacityScope> sites, string category,
        DateTimeOffset? targetAt, ReservationInterval? requestedStay, CancellationToken ct)
    {
        Interlocked.Increment(ref Calls);
        var scope = Assert.Single(sites);
        LastScope = scope;
        LastCategory = category;
        LastPoint = targetAt;
        LastStay = requestedStay;
        if (BeforeResult is not null) await BeforeResult(ct);
        var point = requestedStay?.Start ?? targetAt ?? At;
        var target = new AvailabilityTarget(AvailabilityTarget.PurposeFor(targetAt, requestedStay), category, At, point,
            TimeSpan.FromHours(4), requestedStay, requestedStay, requestedStay is null ? null : true);
        var rows = scope.Resources.Select(r => new ResourceAvailability(r.SlotId, false, false, false, FullRows ? null : false,
            false, false, r.FixedBackup, r.EligibleAtPoint, false, "UNRESERVED", !FullRows, requestedStay is null ? null : false)).ToArray();
        var count = AvailabilityMeasure.Known(rows.Length);
        var calc = new AvailabilityCalculation(target, rows, true, count,
            requestedStay is not null ? AvailabilityMeasure.Inapplicable : count,
            requestedStay is null ? AvailabilityMeasure.Inapplicable : count)
        {
            OccupationObservations = scope.VisibleInventory!.Resources.Select(r =>
            {
                bool occupied = r.VehicleType == "MOTORCYCLE" && OccupiedMotorcycle;
                return new ResourceOccupationObservation(r.SlotId, occupied, occupied);
            }).ToArray()
        };
        var result = new DiscoveryCapacityResult(scope, At, point < At ? null : calc);
        return Enumerable.Repeat(ChangeResult?.Invoke(result) ?? result, ResultCount).ToArray();
    }

    public async ValueTask DisposeAsync()
    {
        Client?.Dispose();
        if (App is not null) await App.DisposeAsync();
        rsa.Dispose();
        File.Delete(keyPath);
    }
}
