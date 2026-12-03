using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmartParking.FacilityService.Application.Discovery;
using SmartParking.FacilityService.Domain;
using SmartParking.FacilityService.Tests.TestDoubles;
using Xunit.Abstractions;

namespace SmartParking.FacilityService.Tests.Discovery;

/// <summary>
/// Isolated Phase B PostgreSQL test harness (PENDING DOCKER while SPARK-415 holds Docker).
/// Every test requires SMARTPARK_STRUCTURE_TEST_CONNECTION pointing at an isolated local PostgreSQL
/// server with CREATE DATABASE permission and drops its throwaway database on completion.
/// </summary>
public sealed class PhaseBFacilityHarnessTests(ITestOutputHelper output)
{
    private const string PublicationSchema = "scripts/database/migrations/20261106_facility_discovery_publication.sql";
    private static readonly DateTimeOffset BaseAt = new(2026, 12, 2, 8, 0, 0, TimeSpan.Zero);
    private static readonly JsonSerializerOptions WireJson = new(JsonSerializerDefaults.Web);

    [StructurePostgresFact, Trait("Category", "Postgres"), Trait("Category", "PhaseB"), Trait("PhaseBScope", "404-406-Temporal")]
    public async Task PhaseB_404_406_TemporalHalfOpenBoundary_EvaluatesAtDbSnapshotWithoutSyntheticExpiryWrite()
    {
        await using var f = await FacilityDiscoveryFixture.CreateAsync(PublicationSchema);
        var version = Guid.NewGuid();
        var windowStart = BaseAt;
        var windowEnd = BaseAt.AddMinutes(10);

        await f.ExecuteAsync($"""
            INSERT INTO facility_discovery_publications(site_id,tenant_id,configuration_version,lot_type,categories)
            VALUES ('{f.SiteId}','{f.TenantId}','{version}','outdoor',ARRAY['CAR']);
            UPDATE parking_slots SET supported_vehicle_type='CAR', physical_state='OCCUPIED' WHERE id='{f.SlotId}';
            INSERT INTO structure_maintenance_windows(tenant_id,site_id,service_window,reason,created_by,enforcement_state)
            VALUES ('{f.TenantId}','{f.SiteId}',tstzrange('{windowStart:O}','{windowEnd:O}','[)'),'PhaseB boundary','{Guid.NewGuid()}','acknowledged');
            """);

        var reader = new DiscoverySlotCandidateReader(f.DataSource);
        await using var db = new ParkingDbContext(new DbContextOptionsBuilder<ParkingDbContext>().UseNpgsql(f.DataSource).Options);
        var reservationReader = new ReservationSlotReader(db);

        async Task<(bool? DiscoveryEligible, string? ReservationOutcome)> ReadBothAsync(DateTimeOffset at)
        {
            var batch = await reader.ReadAsync(new([new(f.SiteId, version)], "CAR", at, null, null), default);
            var site = Assert.Single(batch.Items);
            Assert.True(site.RegisteredMembershipComplete);
            var slot = Assert.Single(site.Slots, s => s.SlotId == f.SlotId);
            var reservation = await reservationReader.CheckSlotEligibilityAsync(f.SlotId, at, at.AddSeconds(1), default);
            return (slot.Eligible, reservation?.Outcome);
        }

        // Half-open [start, end): outside before start, ineligible at start and end-1s, eligible at exact end.
        Assert.Equal((true, "ELIGIBLE"), await ReadBothAsync(windowStart.AddSeconds(-1)));
        Assert.Equal((false, "INELIGIBLE"), await ReadBothAsync(windowStart));
        Assert.Equal((false, "INELIGIBLE"), await ReadBothAsync(windowEnd.AddSeconds(-1)));
        Assert.Equal((true, "ELIGIBLE"), await ReadBothAsync(windowEnd));

        // Reads never synthesize cancelled_at / audit expiry rows or overwrite OCCUPIED state.
        Assert.Equal("OCCUPIED", await f.ScalarAsync<string>($"SELECT physical_state FROM parking_slots WHERE id='{f.SlotId}'"));
        Assert.Equal(0L, await f.ScalarAsync<long>($"SELECT count(*) FROM structure_maintenance_windows WHERE site_id='{f.SiteId}' AND cancelled_at IS NOT NULL"));
    }

    [StructurePostgresFact, Trait("Category", "Postgres"), Trait("Category", "PhaseB"), Trait("PhaseBScope", "407A2-512KiB")]
    public async Task PhaseB_407A2_RealQuery_2048Slots_SerializedPayloadWithin512KiB_And2049SentinelFailsClosed()
    {
        await using var f = await FacilityDiscoveryFixture.CreateAsync(PublicationSchema);
        var version = Guid.NewGuid();
        await f.ExecuteAsync($"""
            INSERT INTO facility_discovery_publications(site_id,tenant_id,configuration_version,lot_type,categories)
            VALUES ('{f.SiteId}','{f.TenantId}','{version}','outdoor',ARRAY['CAR']);
            UPDATE parking_slots SET supported_vehicle_type='CAR' WHERE id='{f.SlotId}';
            INSERT INTO parking_slots(tenant_id,site_id,spatial_unit_id,slot_code,supported_vehicle_type)
            SELECT '{f.TenantId}','{f.SiteId}','{f.UnitId}','S-' || i::text,'CAR'
            FROM generate_series(1, 2047) AS i;
            """);

        var reader = new DiscoverySlotCandidateReader(f.DataSource);
        var query = new ReadDiscoverySlotCandidatesQuery([new(f.SiteId, version)], "CAR", BaseAt, null, null);
        var batch = await reader.ReadAsync(query, default);

        var site = Assert.Single(batch.Items);
        Assert.True(site.RegisteredMembershipComplete);
        Assert.Equal(2048, site.Slots.Count);

        var envelope = JsonSerializer.Serialize(new { success = true, data = batch, traceId = "phase-b-512kib" }, WireJson);
        var utf8Bytes = Encoding.UTF8.GetByteCount(envelope);
        output.WriteLine($"PhaseB_407A2_RealQuery_2048Slots UTF-8 bytes: {utf8Bytes} / {512 * 1024}");
        Assert.True(utf8Bytes <= 512 * 1024, $"Expected <= 524288 bytes, got {utf8Bytes} bytes.");

        // 2049th examined slot triggers fail-closed overflow guard rather than truncating results.
        await f.ExecuteAsync($"""
            INSERT INTO parking_slots(tenant_id,site_id,spatial_unit_id,slot_code,supported_vehicle_type)
            VALUES ('{f.TenantId}','{f.SiteId}','{f.UnitId}','S-2049','CAR');
            """);
        var error = await Assert.ThrowsAsync<StructureException>(() => reader.ReadAsync(query, default));
        Assert.Equal("CATALOGUE_UNAVAILABLE", error.Code);
    }

    [StructurePostgresFact, Trait("Category", "Postgres"), Trait("Category", "PhaseB"), Trait("PhaseBScope", "408-Motorcycle")]
    public async Task PhaseB_408_IsolatedDisjointAndPooledDemoEquivalent_AndCarReservationRegression()
    {
        await using var f = await FacilityDiscoveryFixture.CreateAsync(PublicationSchema);
        var disjointVersion = Guid.NewGuid();
        var pooledSiteId = Guid.NewGuid();
        var pooledUnitId = Guid.NewGuid();
        var pooledVersion = Guid.NewGuid();
        var certifiedEmptySiteId = Guid.NewGuid();
        var certifiedEmptyUnitId = Guid.NewGuid();
        var certifiedEmptySlotId = Guid.NewGuid();
        var certifiedEmptyVersion = Guid.NewGuid();
        var dualSiteId = Guid.NewGuid();
        var dualUnitId = Guid.NewGuid();
        var dualSlotId = Guid.NewGuid();
        var dualVersion = Guid.NewGuid();
        var motoSlotId = Guid.NewGuid();

        await f.ExecuteAsync($"""
            INSERT INTO facility_discovery_publications(site_id,tenant_id,configuration_version,lot_type,categories)
            VALUES ('{f.SiteId}','{f.TenantId}','{disjointVersion}','outdoor',ARRAY['CAR','MOTORCYCLE']);
            UPDATE parking_slots SET supported_vehicle_type='CAR' WHERE id='{f.SlotId}';
            INSERT INTO parking_slots(id,tenant_id,site_id,spatial_unit_id,slot_code,supported_vehicle_type)
            VALUES ('{motoSlotId}','{f.TenantId}','{f.SiteId}','{f.UnitId}','MOTO-01','MOTORCYCLE');

            INSERT INTO parking_sites(id,tenant_id,site_code,name,address)
            VALUES ('{pooledSiteId}','{f.TenantId}','DEMO-ISO','Isolated Pooled Demo Equivalent','Isolated Address');
            INSERT INTO spatial_units(id,tenant_id,site_id,path,unit_type,name,max_capacity)
            VALUES ('{pooledUnitId}','{f.TenantId}','{pooledSiteId}','/{pooledSiteId}/{pooledUnitId}/','ZONE','Zone A',48);
            INSERT INTO spatial_unit_capacities(tenant_id,site_id,spatial_unit_id,vehicle_type,max_capacity)
            VALUES ('{f.TenantId}','{pooledSiteId}','{pooledUnitId}','CAR',48),
                   ('{f.TenantId}','{pooledSiteId}','{pooledUnitId}','MOTORCYCLE',2);
            INSERT INTO facility_discovery_publications(site_id,tenant_id,configuration_version,lot_type,categories)
            VALUES ('{pooledSiteId}','{f.TenantId}','{pooledVersion}','outdoor',ARRAY['CAR','MOTORCYCLE']);

            INSERT INTO parking_sites(id,tenant_id,site_code,name,address)
            VALUES ('{certifiedEmptySiteId}','{f.TenantId}','CAR-ONLY','Certified CAR-only Site','Isolated Address');
            INSERT INTO spatial_units(id,tenant_id,site_id,path,unit_type,name,max_capacity)
            VALUES ('{certifiedEmptyUnitId}','{f.TenantId}','{certifiedEmptySiteId}','/{certifiedEmptySiteId}/{certifiedEmptyUnitId}/','ZONE','Zone A',1);
            INSERT INTO parking_slots(id,tenant_id,site_id,spatial_unit_id,slot_code,supported_vehicle_type)
            VALUES ('{certifiedEmptySlotId}','{f.TenantId}','{certifiedEmptySiteId}','{certifiedEmptyUnitId}','C-01','CAR');
            INSERT INTO facility_discovery_publications(site_id,tenant_id,configuration_version,lot_type,categories)
            VALUES ('{certifiedEmptySiteId}','{f.TenantId}','{certifiedEmptyVersion}','outdoor',ARRAY['CAR','MOTORCYCLE']);

            INSERT INTO parking_sites(id,tenant_id,site_code,name,address)
            VALUES ('{dualSiteId}','{f.TenantId}','DUAL-ISO','Contradictory Dual Category Site','Isolated Address');
            INSERT INTO spatial_units(id,tenant_id,site_id,path,unit_type,name,max_capacity)
            VALUES ('{dualUnitId}','{f.TenantId}','{dualSiteId}','/{dualSiteId}/{dualUnitId}/','ZONE','Zone A',1);
            INSERT INTO parking_slots(id,tenant_id,site_id,spatial_unit_id,slot_code,supported_vehicle_type)
            VALUES ('{dualSlotId}','{f.TenantId}','{dualSiteId}','{dualUnitId}','D-01','CAR');
            INSERT INTO slot_compatibilities(tenant_id,site_id,slot_id,vehicle_type)
            VALUES ('{f.TenantId}','{dualSiteId}','{dualSlotId}','CAR'),
                   ('{f.TenantId}','{dualSiteId}','{dualSlotId}','MOTORCYCLE');
            INSERT INTO facility_discovery_publications(site_id,tenant_id,configuration_version,lot_type,categories)
            VALUES ('{dualSiteId}','{f.TenantId}','{dualVersion}','outdoor',ARRAY['CAR','MOTORCYCLE']);
            """);

        await using var db = new ParkingDbContext(new DbContextOptionsBuilder<ParkingDbContext>().UseNpgsql(f.DataSource).Options);
        var reservationReader = new ReservationSlotReader(db);
        var carDecision = await reservationReader.CheckSlotEligibilityAsync(f.SlotId, BaseAt, BaseAt.AddHours(1), default);
        var motoDecision = await reservationReader.CheckSlotEligibilityAsync(motoSlotId, BaseAt, BaseAt.AddHours(1), default);

        // ReservationSlotReader remains strictly CAR-only.
        Assert.Equal("ELIGIBLE", carDecision?.Outcome);
        Assert.Equal("INELIGIBLE", motoDecision?.Outcome);

        // CAR discovery never cross-substitutes the named MOTORCYCLE slot.
        var reader = new DiscoverySlotCandidateReader(f.DataSource);
        var carBatch = await reader.ReadAsync(
            new([new(f.SiteId, disjointVersion), new(pooledSiteId, pooledVersion), new(certifiedEmptySiteId, certifiedEmptyVersion)], "CAR", BaseAt, null, null),
            default);
        Assert.Equal(3, carBatch.Items.Count);
        Assert.True(carBatch.Items[0].RegisteredMembershipComplete);
        Assert.Equal(f.SlotId, Assert.Single(carBatch.Items[0].Slots).SlotId);
        Assert.Empty(carBatch.Items[1].Slots);
        Assert.Equal(certifiedEmptySlotId, Assert.Single(carBatch.Items[2].Slots).SlotId);

        // MOTORCYCLE discovery certifies named exhaustive sites, fails closed on pooled-only & dual-category,
        // and certifies complete-empty when no motorcycle pool or conflicting slots exist.
        var motoBatch = await reader.ReadAsync(
            new([
                new(f.SiteId, disjointVersion),
                new(pooledSiteId, pooledVersion),
                new(certifiedEmptySiteId, certifiedEmptyVersion),
                new(dualSiteId, dualVersion)
            ], "MOTORCYCLE", BaseAt, null, null),
            default);
        Assert.Equal(4, motoBatch.Items.Count);

        var namedMotoSite = motoBatch.Items[0];
        Assert.True(namedMotoSite.RegisteredMembershipComplete);
        var namedMotoSlot = Assert.Single(namedMotoSite.Slots);
        Assert.Equal((motoSlotId, (bool?)true, (bool?)false), (namedMotoSlot.SlotId, namedMotoSlot.Eligible, namedMotoSlot.FixedBackup));

        var pooledSite = motoBatch.Items[1];
        Assert.False(pooledSite.RegisteredMembershipComplete);
        Assert.Empty(pooledSite.Slots);

        var certifiedEmptySite = motoBatch.Items[2];
        Assert.True(certifiedEmptySite.RegisteredMembershipComplete);
        Assert.Empty(certifiedEmptySite.Slots);

        var dualSite = motoBatch.Items[3];
        Assert.False(dualSite.RegisteredMembershipComplete);
        Assert.Empty(dualSite.Slots);
    }

    [StructurePostgresFact, Trait("Category", "Postgres"), Trait("Category", "PhaseB"), Trait("PhaseBScope", "393-AddUnit-Offline")]
    public async Task PhaseB_393_AddUnit_OfflineOperationsAndBroker_CommitsStructureAndOutboxAtomically()
    {
        await using var env = await FacilitySlice3IsolatedDatabaseEnv.CreateAsync();
        await using var provider = env.BuildProvider(outboxDeliveryEnabled: false, rabbitMqConnection: null);
        var owner = new OwnerScope(env.ActorId, env.TenantId);

        Guid floorId;
        using (var scope = provider.CreateScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<IParkingStructureRepository>();
            await using var edit = await repo.BeginEditAsync(owner, env.SiteId, null, CancellationToken.None);
            floorId = edit.Structure.AddUnit(UnitType.FLOOR, "L2", maxCapacity: 0);
            await edit.CommitAsync(null, null, CancellationToken.None);
        }

        Assert.Equal(1L, await env.ScalarLongAsync($"SELECT count(*) FROM spatial_units WHERE id = '{floorId}' AND name = 'L2'"));
        Assert.True(await env.CountOutboxMessagesAsync() >= 1L);
    }
}
