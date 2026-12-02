using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using SmartParking.OperationService.API.Controllers;
using SmartParking.OperationService.Application.Discovery;
using SmartParking.OperationService.Application.DTOs;
using SmartParking.OperationService.Application.Usecase.ReservationGate;
using SmartParking.OperationService.Infrastructure.Clients;

namespace SmartParking.OperationService.Tests;

public sealed class SimulatedParkingScanContractTests
{
    private readonly Guid tenant = Guid.NewGuid(), site = Guid.NewGuid(), version = Guid.NewGuid(), slot = Guid.NewGuid();

    [Theory]
    [InlineData("valid")]
    [InlineData("empty")]
    [InlineData("missingEligible")]
    [InlineData("missingBackup")]
    [InlineData("missingEnd")]
    [InlineData("foreign")]
    [InlineData("wrongSite")]
    [InlineData("revision")]
    [InlineData("incomplete")]
    [InlineData("duplicate")]
    [InlineData("ambiguousCategory")]
    [InlineData("wrongPoint")]
    [InlineData("noTimezone")]
    [InlineData("oversizePopulation")]
    [InlineData("oversizeBody")]
    public async Task ReadsOnlyTheAgreedSingleSiteCarRepresentation(string mode)
    {
        var when = "2026-12-02T03:00:00Z";
        JsonNode row = new JsonObject { ["slotId"] = slot, ["eligible"] = null, ["fixedBackup"] = false };
        var rows = new JsonArray(row);
        var member = new JsonObject { ["siteId"] = site, ["tenantId"] = tenant, ["configurationVersion"] = version,
            ["registeredMembershipComplete"] = true, ["slots"] = rows };
        var batch = new JsonObject { ["asOf"] = when, ["at"] = when, ["startAt"] = null, ["endAt"] = null,
            ["items"] = new JsonArray(member) };
        switch (mode)
        {
            case "empty": rows.Clear(); break;
            case "missingEligible": row.AsObject().Remove("eligible"); break;
            case "missingBackup": row.AsObject().Remove("fixedBackup"); break;
            case "missingEnd": batch.Remove("endAt"); break;
            case "foreign": member["tenantId"] = Guid.NewGuid(); break;
            case "wrongSite": member["siteId"] = Guid.NewGuid(); break;
            case "revision": member["configurationVersion"] = Guid.Empty; break;
            case "incomplete": member["registeredMembershipComplete"] = false; break;
            case "duplicate": rows.Add(row.DeepClone()); break;
            case "ambiguousCategory": row["vehicleType"] = "MOTORCYCLE"; break;
            case "wrongPoint": batch["at"] = "2026-12-02T03:01:00Z"; break;
            case "noTimezone": batch["asOf"] = when.TrimEnd('Z'); break;
            case "oversizePopulation":
                for (var i = 0; i < 2048; i++)
                    rows.Add(new JsonObject { ["slotId"] = Guid.NewGuid(), ["eligible"] = true, ["fixedBackup"] = false });
                break;
        }
        var envelope = new JsonObject { ["success"] = true, ["traceId"] = "test", ["data"] = batch };
        using var handler = new CandidateTransport(site, envelope.ToJsonString() + (mode == "oversizeBody" ? new string(' ', 512 * 1024) : ""));
        using var rsa = RSA.Create(2048);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> {
            ["ReservationIntegration:Enabled"] = "true", ["ReservationIntegration:OperationsPrivateKeyPem"] = rsa.ExportPkcs8PrivateKeyPem()
        }).Build();
        var client = new DiscoveryOwners(handler, new DiscoveryOrigins(new Uri("https://facility.test"), null, null), config);
        if (mode is "valid" or "empty")
        {
            var scope = await client.ReadScanStructureAsync(tenant, site, default);
            Assert.Equal((tenant, site, version, true), (scope.TenantId, scope.SiteId, scope.ConfigurationVersion, scope.PointStockComplete));
            if (mode == "empty") Assert.Empty(scope.Resources);
            else
            {
                var resource = Assert.Single(scope.Resources);
                Assert.Equal("CAR", Assert.Single(resource.CompatibleCategories));
                Assert.Equal(slot, resource.SlotId);
                Assert.Null(resource.EligibleAtPoint);
                Assert.False(resource.FixedBackup);
            }
        }
        else await Assert.ThrowsAsync<DiscoveryFailure>(() => client.ReadScanStructureAsync(tenant, site, default));
        Assert.Equal(1, handler.Calls);
    }

    private sealed class CandidateTransport(Guid site, string response) : HttpMessageHandler, IHttpClientFactory
    {
        public int Calls { get; private set; }
        public HttpClient CreateClient(string name)
        {
            Assert.Equal("discovery-facility", name);
            return new(this, disposeHandler: false);
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("https://facility.test/internal/discovery/v1/slot-candidates:read", request.RequestUri!.AbsoluteUri);
            Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
            var jwt = new JwtSecurityTokenHandler().ReadJwtToken(request.Headers.Authorization.Parameter);
            Assert.Contains(jwt.Claims, c => c.Type == "permission" && c.Value == "discovery:slot-candidates:read");
            var actual = JsonNode.Parse(await request.Content!.ReadAsStringAsync(ct));
            var expected = JsonSerializer.SerializeToNode(new { purpose = "SIMULATED_SCAN", sites = new[] { new { siteId = site } }, vehicleType = "CAR" });
            Assert.True(JsonNode.DeepEquals(expected, actual));
            return new(HttpStatusCode.OK) { Content = new StringContent(response, Encoding.UTF8, "application/json") };
        }
    }

    [Fact]
    public async Task ExistingScanRouteDispatchesOnlyTheSiteAndReference()
    {
        var method = typeof(ParkingSessionsController).GetMethod(nameof(ParkingSessionsController.ScanLocation))!;
        Assert.Equal("{referenceId:guid}/scan", method.GetCustomAttribute<HttpPostAttribute>()!.Template);
        var mediator = DispatchProxy.Create<IMediator, ScanMediator>();
        var reference = Guid.NewGuid();
        var result = await new ParkingSessionsController(mediator).ScanLocation(reference, site, default);
        Assert.IsType<OkObjectResult>(result);
        Assert.Equal(new ScanParkingSessionCommand(site, reference), ((ScanMediator)mediator).Request);
    }

    public class ScanMediator : DispatchProxy
    {
        public ScanParkingSessionCommand? Request { get; private set; }
        protected override object Invoke(MethodInfo? method, object?[]? args)
        {
            Request = Assert.IsType<ScanParkingSessionCommand>(args![0]);
            return Task.FromResult<ParkingSessionHistoryEntry>(null!);
        }
    }
}
