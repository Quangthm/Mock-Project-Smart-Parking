using Microsoft.EntityFrameworkCore;
using SmartParking.OperationService.Domain.Reservations;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using SmartParking.FacilityService.API;
using SmartParking.FacilityService.API.Controllers;
using SmartParking.FacilityService.Application.Discovery;
using SmartParking.FacilityService.Domain;
using SmartParking.FacilityService.Infrastructure;
using SmartParking.FacilityService.Persistence;

namespace SmartParking.FacilityService.Tests;

public sealed class DiscoverySlotCandidateTests
{
    private const string PublicationSchema = "scripts/database/migrations/20261106_facility_discovery_publication.sql";
    private static readonly DateTimeOffset At = new(2026, 11, 27, 8, 0, 0, TimeSpan.Zero);
    private static async Task<ReadDiscoverySlotCandidatesQuery> Publish(FacilityDiscoveryFixture f)
    {
        var version = Guid.NewGuid();
        await f.ExecuteAsync($"""
            INSERT INTO facility_discovery_publications(site_id,tenant_id,configuration_version,lot_type,categories)
            VALUES ('{f.SiteId}','{f.TenantId}','{version}','outdoor',ARRAY['CAR']);
            UPDATE parking_slots SET supported_vehicle_type='CAR' WHERE id='{f.SlotId}';
            """);
        return new([new(f.SiteId, version)], "CAR", At, null, null);
    }

    [StructurePostgresFact]
    public async Task MaintenanceAtCheckoutAllowsStayWhileBufferedConflictBlocksBothOperationsPaths()
    {
        await using var f = await FacilityDiscoveryFixture.CreateAsync(PublicationSchema);
        var end = At.AddHours(1);
        var query = (await Publish(f)) with { StartAt = At, EndAt = end };
        await f.ExecuteAsync($"""
            INSERT INTO structure_maintenance_windows(tenant_id,site_id,service_window,reason,created_by,enforcement_state)
                VALUES ('{f.TenantId}','{f.SiteId}',tstzrange('{end:O}','{end.AddHours(1):O}','[)'),'test','{Guid.NewGuid()}','acknowledged');
            """);
        var site = Assert.Single((await new DiscoverySlotCandidateReader(f.DataSource).ReadAsync(query, default)).Items);
        Assert.True(site.RegisteredMembershipComplete);
        var candidate = Assert.Single(site.Slots);
        Assert.True(candidate.Eligible);
        Assert.False(candidate.FixedBackup);
        await using var db = new ParkingDbContext(new DbContextOptionsBuilder<ParkingDbContext>().UseNpgsql(f.DataSource).Options);
        var selected = await new ReservationSlotReader(db).CheckSlotEligibilityAsync(f.SlotId, At, end, default);
        Assert.Equal("ELIGIBLE", selected?.Outcome);
        var buffered = end.AddMinutes(15);
        var proposed = new CapacityDemand(Guid.NewGuid(), f.SlotId, At, buffered);
        foreach (var start in new[] { end, buffered })
        {
            CapacityDemand[] conflicts = [new(Guid.NewGuid(), f.SlotId, start, start.AddHours(1))];
            var admission = ReservationAvailability.Evaluate(proposed, conflicts, [], null, At, TimeSpan.Zero);
            var count = ReservationAvailability.Calculate(new(AvailabilityEvaluationPurpose.Interval, "CAR", At, At,
                TimeSpan.Zero, new(At, end), new(At, buffered), true),
                [new(f.SlotId, ["CAR"], true, true)], conflicts, [], [], null, AvailabilityCoverage.Complete, default).BookableCount;
            Assert.Equal(start == buffered, admission.Allowed);
            Assert.Equal(admission.Allowed ? 1 : 0, count);
        }
    }

    [StructurePostgresFact]
    public async Task BatchReturnsEmptySitesAndCompleteCompatibleRegisteredSlotsInTrustedScope()
    {
        await using var f = await FacilityDiscoveryFixture.CreateAsync(PublicationSchema);
        var query = await Publish(f);
        var empty = Guid.NewGuid();
        var version = Guid.NewGuid();
        var backup = Guid.NewGuid();
        var excluded = Guid.NewGuid();
        await f.ExecuteAsync($"""
            INSERT INTO parking_sites(id,tenant_id,site_code,name,address) VALUES ('{empty}','{f.TenantId}','empty','empty','empty');
            INSERT INTO facility_discovery_publications(site_id,tenant_id,configuration_version,lot_type,categories)
                VALUES ('{empty}','{f.TenantId}','{version}','outdoor',ARRAY['CAR']);
            UPDATE parking_slots SET supported_vehicle_type='MOTORCYCLE', physical_state='OCCUPIED' WHERE id='{f.SlotId}';
            INSERT INTO slot_compatibilities(tenant_id,site_id,slot_id,vehicle_type) VALUES ('{f.TenantId}','{f.SiteId}','{f.SlotId}','CAR');
            INSERT INTO parking_slots(id,tenant_id,site_id,spatial_unit_id,slot_code,supported_vehicle_type,reservation_state)
                VALUES ('{backup}','{f.TenantId}','{f.SiteId}','{f.UnitId}','backup','CAR','BACKUP'),
                       ('{excluded}','{f.TenantId}','{f.SiteId}','{f.UnitId}','moto','CAR',NULL);
            INSERT INTO slot_compatibilities(tenant_id,site_id,slot_id,vehicle_type) VALUES ('{f.TenantId}','{f.SiteId}','{excluded}','MOTORCYCLE');
            INSERT INTO parking_slots(tenant_id,site_id,spatial_unit_id,slot_code,supported_vehicle_type,deleted_at)
                VALUES ('{f.TenantId}','{f.SiteId}','{f.UnitId}','gone','CAR',now());
            """);
        var reader = new DiscoverySlotCandidateReader(f.DataSource);
        var batch = await reader.ReadAsync(query with { Sites = [new(empty, version), query.Sites[0]] }, default);
        Assert.Equal(2, batch.Items.Count);
        Assert.True(batch.Items[0].RegisteredMembershipComplete);
        Assert.Empty(batch.Items[0].Slots);
        var site = batch.Items[1];
        Assert.Equal((f.SiteId, f.TenantId, query.Sites[0].ConfigurationVersion, true),
            (site.SiteId, site.TenantId, site.ConfigurationVersion, site.RegisteredMembershipComplete));
        Assert.Equal(2, site.Slots.Count);
        var occupied = Assert.Single(site.Slots, s => s.SlotId == f.SlotId);
        Assert.Equal((true, false), (occupied.Eligible, occupied.FixedBackup));
        var backupSlot = Assert.Single(site.Slots, s => s.SlotId == backup);
        Assert.Equal((true, true), (backupSlot.Eligible, backupSlot.FixedBackup));
    }

    [StructurePostgresFact]
    public async Task IntervalAndInstantApplyHalfOpenMaintenanceAndScopeOnlyToAffectedSlots()
    {
        await using var f = await FacilityDiscoveryFixture.CreateAsync(PublicationSchema);
        var query = await Publish(f);
        var reader = new DiscoverySlotCandidateReader(f.DataSource);
        var other = Guid.NewGuid();
        await f.ExecuteAsync($"""
            INSERT INTO parking_slots(id,tenant_id,site_id,spatial_unit_id,slot_code,supported_vehicle_type)
                VALUES ('{other}','{f.TenantId}','{f.SiteId}','{f.UnitId}','B','CAR');
            INSERT INTO structure_maintenance_windows(tenant_id,site_id,unit_id,slot_id,service_window,reason,created_by)
                VALUES ('{f.TenantId}','{f.SiteId}','{f.UnitId}','{f.SlotId}',
                    tstzrange('{At:O}','{At.AddMinutes(10):O}','[)'),'test','{Guid.NewGuid()}');
            """);
        var instant = Assert.Single((await reader.ReadAsync(query, default)).Items);
        Assert.True(instant.RegisteredMembershipComplete);
        var affectedInstant = Assert.Single(instant.Slots, s => s.SlotId == f.SlotId);
        Assert.Null(affectedInstant.Eligible);
        Assert.False(affectedInstant.FixedBackup);
        var unaffectedInstant = Assert.Single(instant.Slots, s => s.SlotId == other);
        Assert.Equal((true, false), (unaffectedInstant.Eligible, unaffectedInstant.FixedBackup));

        var endingAtStart = query with { StartAt = At.AddMinutes(-30), EndAt = At };
        var beforeMaint = Assert.Single((await reader.ReadAsync(endingAtStart, default)).Items);
        Assert.True(beforeMaint.RegisteredMembershipComplete);
        Assert.All(beforeMaint.Slots, s => Assert.Equal((true, false), (s.Eligible, s.FixedBackup)));

        var atEnd = Assert.Single((await reader.ReadAsync(query with { At = At.AddMinutes(10) }, default)).Items);
        Assert.True(atEnd.RegisteredMembershipComplete);
        Assert.All(atEnd.Slots, s => Assert.Equal((true, false), (s.Eligible, s.FixedBackup)));

        var overlap = query with { StartAt = At.AddMinutes(-5), EndAt = At.AddMinutes(1) };
        var pendingOverlap = Assert.Single((await reader.ReadAsync(overlap, default)).Items);
        Assert.True(pendingOverlap.RegisteredMembershipComplete);
        Assert.Null(Assert.Single(pendingOverlap.Slots, s => s.SlotId == f.SlotId).Eligible);

        await f.ExecuteAsync($"UPDATE structure_maintenance_windows SET slot_id=NULL, unit_id=NULL,enforcement_state='acknowledged' WHERE site_id='{f.SiteId}'");
        var closed = Assert.Single((await reader.ReadAsync(overlap, default)).Items);
        Assert.True(closed.RegisteredMembershipComplete);
        Assert.All(closed.Slots, s => Assert.Equal((false, false), (s.Eligible, s.FixedBackup)));
    }

    [StructurePostgresFact]
    public async Task UnknownEvidenceAndBrokenAncestryNeverLookLikeEmptyCapacity()
    {
        await using var f = await FacilityDiscoveryFixture.CreateAsync(PublicationSchema);
        var query = await Publish(f);
        var reader = new DiscoverySlotCandidateReader(f.DataSource);
        async Task Check(bool complete, bool? eligible, bool? fixedBackup)
        {
            var site = Assert.Single((await reader.ReadAsync(query, default)).Items);
            Assert.Equal(complete, site.RegisteredMembershipComplete);
            var slot = Assert.Single(site.Slots);
            Assert.Equal((eligible, fixedBackup), (slot.Eligible, slot.FixedBackup));
        }
        await f.ExecuteAsync($"UPDATE parking_slots SET physical_state='UNKNOWN' WHERE id='{f.SlotId}'");
        await Check(true, null, false);
        await f.ExecuteAsync($"UPDATE parking_slots SET physical_state='AVAILABLE', supported_vehicle_type=NULL WHERE id='{f.SlotId}'");
        var missingCategory = Assert.Single((await reader.ReadAsync(query, default)).Items);
        Assert.False(missingCategory.RegisteredMembershipComplete);
        Assert.Empty(missingCategory.Slots);
        await f.ExecuteAsync($"UPDATE parking_slots SET supported_vehicle_type='CAR' WHERE id='{f.SlotId}'; UPDATE spatial_units SET deleted_at=now() WHERE id='{f.UnitId}'");
        await Check(true, false, false);
        await f.ExecuteAsync($"UPDATE spatial_units SET deleted_at=NULL,parent_id=id WHERE id='{f.UnitId}'");
        await Check(true, null, null);
    }

    [StructurePostgresFact]
    public async Task RejectsStalePublicationConflictingTenantAndOversizedInventory()
    {
        await using var f = await FacilityDiscoveryFixture.CreateAsync(PublicationSchema);
        var query = await Publish(f);
        var reader = new DiscoverySlotCandidateReader(f.DataSource);
        async Task Reject(ReadDiscoverySlotCandidatesQuery request, string code) =>
            Assert.Equal(code, (await Assert.ThrowsAsync<StructureException>(() => reader.ReadAsync(request, default))).Code);
        await Reject(query with { Sites = [new(f.SiteId, Guid.NewGuid())] }, "SEARCH_CHANGED");
        await f.ExecuteAsync($"UPDATE parking_slots SET tenant_id='{Guid.NewGuid()}' WHERE id='{f.SlotId}'");
        await Reject(query, "CATALOGUE_UNAVAILABLE");
        await f.ExecuteAsync($"""
            UPDATE parking_slots SET tenant_id='{f.TenantId}' WHERE id='{f.SlotId}';
            INSERT INTO parking_slots(tenant_id,site_id,spatial_unit_id,slot_code,supported_vehicle_type)
                SELECT '{f.TenantId}','{f.SiteId}','{f.UnitId}',i::text,'CAR' FROM generate_series(1,2048) i;
            """);
        await Reject(query, "CATALOGUE_UNAVAILABLE");
        await f.ExecuteAsync($"DELETE FROM facility_discovery_publications WHERE site_id='{f.SiteId}'");
        await Reject(query, "SEARCH_CHANGED");
    }

    [StructurePostgresFact]
    public async Task PrivateEndpointRequiresOperationsJwtWithOnlyTheDiscoveryPermissionNeeded()
    {
        await using var f = await FacilityDiscoveryFixture.CreateAsync(PublicationSchema);
        var query = await Publish(f);
        using var rsa = RSA.Create(2048);
        await using var host = FacilityHost.Build([], builder =>
        {
            builder.Configuration.Sources.Clear();
            builder.Configuration.AddInMemoryCollection();
            builder.Configuration["Services:Key"] = "candidate-endpoint-synthetic-service-key";
            builder.Configuration["ReservationIntegration:Enabled"] = "true";
            builder.Configuration["ReservationIntegration:OperationsPublicKeyPem"] = rsa.ExportRSAPublicKeyPem();
            builder.WebHost.UseTestServer();
            builder.Services.AddControllers().AddApplicationPart(typeof(FacilityHost).Assembly);
            builder.Host.ConfigureContainer<IServiceCollection>((_, services) =>
            {
                services.AddSingleton(f.DataSource);
            });
        });
        await host.StartAsync();
        using var http = host.GetTestClient();
        const string route = DiscoverySlotCandidatesController.RoutePath;
        using var anonymous = await http.PostAsJsonAsync(route, query);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        http.DefaultRequestHeaders.Add("X-Service-Key", "candidate-endpoint-synthetic-service-key");
        using var legacy = await http.PostAsJsonAsync(route, query);
        Assert.Equal(HttpStatusCode.Unauthorized, legacy.StatusCode);
        http.DefaultRequestHeaders.Remove("X-Service-Key");
        void Authorize(string permission)
        {
            var issuer = "SmartParking.OperationService";
            var jwt = new JwtSecurityToken(issuer, "SmartParking.FacilityService",
                [new Claim("sub", issuer), new Claim("sender", issuer), new Claim("permission", permission)],
                expires: DateTime.UtcNow.AddMinutes(1),
                signingCredentials: new SigningCredentials(new RsaSecurityKey(rsa), SecurityAlgorithms.RsaSha256));
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(jwt));
        }
        Authorize("reservation:facility-dependency");
        using var wrong = await http.PostAsJsonAsync(route, query);
        Assert.Equal(HttpStatusCode.Forbidden, wrong.StatusCode);
        Authorize(ReservationServiceAuthentication.DiscoveryCandidates);
        using var reservation = await http.GetAsync($"/internal/reservation-dependencies/v1/slots/{f.SlotId}");
        Assert.Equal(HttpStatusCode.Forbidden, reservation.StatusCode);
        using var response = await http.PostAsJsonAsync(route, query);
        response.EnsureSuccessStatusCode();
        Assert.True(response.Headers.CacheControl?.NoStore);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(json.RootElement.GetProperty("success").GetBoolean());
        Assert.Equal(f.SlotId, json.RootElement.GetProperty("data").GetProperty("items")[0]
            .GetProperty("slots")[0].GetProperty("slotId").GetGuid());
        using var invalid = await http.PostAsJsonAsync(route, query with { VehicleType = "TRUCK" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var changed = await http.PostAsJsonAsync(route, query with { Sites = [new(f.SiteId, Guid.NewGuid())] });
        Assert.Equal(HttpStatusCode.Conflict, changed.StatusCode);
    }

    [StructurePostgresFact]
    public async Task ScanResolvesCurrentPublicationAndIgnoresLegacyOccupation()
    {
        await using var f = await FacilityDiscoveryFixture.CreateAsync(PublicationSchema);
        var published = await Publish(f);
        await f.ExecuteAsync($"UPDATE parking_slots SET physical_state='OCCUPIED',reservation_state='BACKUP' WHERE id='{f.SlotId}'");
        var result = await new DiscoverySlotCandidateReader(f.DataSource).ReadAsync(
            new([new(f.SiteId)], "CAR", Purpose: "SIMULATED_SCAN"), default);
        var site = Assert.Single(result.Items);
        Assert.Equal(published.Sites[0].ConfigurationVersion, site.ConfigurationVersion);
        Assert.Equal(result.AsOf, result.At);
        var slot = Assert.Single(site.Slots);
        Assert.True(slot.Eligible);
        Assert.True(slot.FixedBackup);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("SIMULATED_SCAN")]
    public async Task ExistingCandidateRouteSeparatesStructuralAndPublicWireFields(string? purpose)
    {
        var site = Guid.NewGuid();
        var version = Guid.NewGuid();
        var batch = new DiscoveryCandidateBatch(At, At, null, null,
            [new(site, Guid.NewGuid(), version, true,
                [new(Guid.NewGuid(), "ELIGIBLE", "OCCUPIED", At) { Eligible = true, FixedBackup = false }])]);
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMediatR(config => config.RegisterServicesFromAssemblyContaining<ReadDiscoverySlotCandidatesHandler>());
        services.AddSingleton<IDiscoverySlotCandidateReader>(new CandidateFixture(batch));
        using var provider = services.BuildServiceProvider();
        var controller = new DiscoverySlotCandidatesController(provider.GetRequiredService<MediatR.IMediator>())
        {
            ControllerContext = new() { HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext() }
        };
        var query = purpose is null ? new ReadDiscoverySlotCandidatesQuery([new(site, version)], "CAR", At) :
            new([new(site)], "CAR", Purpose: purpose);
        var response = Assert.IsType<Microsoft.AspNetCore.Mvc.OkObjectResult>(await controller.Read(query, default));
        var json = JsonSerializer.SerializeToElement(response.Value, JsonSerializerOptions.Web);
        var member = json.GetProperty("data").GetProperty("items")[0];
        var item = member.GetProperty("slots")[0];
        if (purpose is null)
        {
            Assert.True(member.GetProperty("complete").GetBoolean());
            Assert.Equal("OCCUPIED", item.GetProperty("physicalState").GetString());
            Assert.False(item.TryGetProperty("eligible", out _));
        }
        else
        {
            Assert.True(member.GetProperty("registeredMembershipComplete").GetBoolean());
            Assert.Equal(new[] { "eligible", "fixedBackup", "slotId" }, item.EnumerateObject().Select(x => x.Name).Order());
            Assert.True(item.GetProperty("eligible").GetBoolean());
            Assert.False(item.GetProperty("fixedBackup").GetBoolean());
        }
    }

    private sealed class CandidateFixture(DiscoveryCandidateBatch batch) : IDiscoverySlotCandidateReader
    {
        public Task<DiscoveryCandidateBatch> ReadAsync(ReadDiscoverySlotCandidatesQuery query, CancellationToken ct) =>
            Task.FromResult(batch);
    }

    [Fact]
    public void ScanAcceptsOneCurrentCarSiteOnly()
    {
        var query = new ReadDiscoverySlotCandidatesQuery([new(Guid.NewGuid())], "CAR", Purpose: "SIMULATED_SCAN");
        var validator = new ReadDiscoverySlotCandidatesValidator();
        Assert.True(validator.Validate(query).IsValid);
        Assert.False(validator.Validate(query with { Purpose = null }).IsValid);
        Assert.False(validator.Validate(query with { VehicleType = "MOTORCYCLE" }).IsValid);
        Assert.False(validator.Validate(query with { At = DateTimeOffset.UtcNow }).IsValid);
        Assert.False(validator.Validate(query with { Sites = [.. query.Sites, new(Guid.NewGuid())] }).IsValid);
    }

    [Fact]
    public void RejectsDuplicateOversizedAndUnpairedRequests()
    {
        var site = new DiscoverySiteRequest(Guid.NewGuid(), Guid.NewGuid());
        var query = new ReadDiscoverySlotCandidatesQuery([site], "CAR", At, null, null);
        var validator = new ReadDiscoverySlotCandidatesValidator();
        Assert.True(validator.Validate(query).IsValid);
        Assert.False(validator.Validate(query with { Sites = [site, site] }).IsValid);
        Assert.False(validator.Validate(query with { Sites = [] }).IsValid);
        Assert.False(validator.Validate(query with { Sites = Enumerable.Range(0,101)
            .Select(_ => new DiscoverySiteRequest(Guid.NewGuid(), Guid.NewGuid())).ToArray() }).IsValid);
        Assert.False(validator.Validate(query with { StartAt = At }).IsValid);
        Assert.False(validator.Validate(query with { StartAt = At, EndAt = At }).IsValid);
    }
}
