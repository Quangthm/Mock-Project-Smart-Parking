using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using SmartParking.FacilityService.Application;
using SmartParking.FacilityService.Application.Common.Interfaces.Persistence;
using SmartParking.FacilityService.Domain;
using SmartParking.FacilityService.Persistence;

namespace SmartParking.FacilityService.Tests;

public sealed class AdditionalSitePublicationTests
{
    [StructurePostgresFact]
    public async Task AuthorizedDevelopmentCreationCanPublishOnlyAfterExplicitScopedReviewAndRealStructure()
    {
        await using var f = await FacilityDiscoveryFixture.CreateAsync();
        var dev = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = "Development" }).Environment;
        var prod = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = "Production" }).Environment;
        var owner = new OwnerScope(Guid.NewGuid(), f.TenantId);
        var created = new SiteProfile(Guid.NewGuid(), f.TenantId, "ADDITIONAL", "Additional", "Test address",
            10, 106, true, 0, LotType: "outdoor", ModelFileName: "outdoor_parking_lot.glb", MaxFloors: 1);
        var creator = new PostgresParkingStructureRepository(f.DataSource, dev);
        var reviewed = DateTimeOffset.UtcNow.AddMinutes(-1);
        // Establish only the original onboarding receipt in this disposable database.
        await f.ExecuteAsync($"""
            INSERT INTO parking_sites(id,tenant_id,site_code,name,address) VALUES ('{f.TenantId}','{f.TenantId}','ORIGINAL','Initial','Initial address');
            INSERT INTO owner_onboarding_provisions(application_id,site_id,payload) VALUES ('{f.TenantId}','{f.TenantId}',jsonb_build_object());
            """);
        var rolledBack = created with { Id = Guid.NewGuid(), Code = "ROLLBACK" };
        await f.ExecuteAsync($"ALTER TABLE structure_change_audit ADD CHECK (site_id <> '{rolledBack.Id}')");
        var failedAudit = await Assert.ThrowsAsync<Npgsql.PostgresException>(() => creator.CreateAsync(owner, rolledBack, default));
        Assert.Equal(Npgsql.PostgresErrorCodes.CheckViolation, failedAudit.SqlState);
        Assert.False(await f.ScalarAsync<bool>($"SELECT EXISTS (SELECT FROM parking_sites WHERE id='{rolledBack.Id}')"));
        await Assert.ThrowsAsync<StructureException>(() => creator.CreateAsync(owner with { TenantId = Guid.NewGuid() }, created, default));
        await creator.CreateAsync(owner, created, default);
        var nonDevSite = created with { Id = Guid.NewGuid(), Code = "OTHER" };
        await new PostgresParkingStructureRepository(f.DataSource, prod).CreateAsync(owner, nonDevSite, default);
        await using var db = new ParkingDbContext(new DbContextOptionsBuilder<ParkingDbContext>().UseNpgsql(f.DataSource).Options);
        var directory = new FacilityDirectoryStore(db, new UnitOfWork(db), dev);
        var query = new SiteValidation([created.Id], [f.TenantId], owner.UserId, reviewed);
        Assert.Equal("outdoor", Assert.Single(await directory.ValidateSitesAsync(query, default)).AdditionalSiteLotType);
        Assert.Empty(await directory.ValidateSitesAsync(query with { SiteIds = [nonDevSite.Id] }, default));
        Assert.Empty(await directory.ValidateSitesAsync(query with { AdditionalSiteOwnerId = Guid.NewGuid() }, default));
        Assert.Empty(await directory.ValidateSitesAsync(query with { OwnerReviewedAt = DateTimeOffset.UtcNow.AddHours(1) }, default));
        Assert.Empty(await new FacilityDirectoryStore(db, new UnitOfWork(db), prod).ValidateSitesAsync(query, default));

        var store = new DiscoveryCatalogueStore(f.DataSource, dev);
        var filter = new CatalogueFilter(10,106,5,"CAR",null,50);
        var fields = new PublishSite(created.Name, created.Address, 10, 106, "outdoor", ["CAR"], null);
        var approval = new ApprovedSite(created.Id, f.TenantId, "outdoor", owner.UserId, reviewed);
        Assert.Empty((await store.List(filter, null, default)).Items);
        await Assert.ThrowsAsync<StructureException>(() => store.Publish(approval, fields, default));
        var unit = Guid.NewGuid();
        await f.ExecuteAsync($"""
            INSERT INTO spatial_units(id,tenant_id,site_id,path,unit_type,name) VALUES ('{unit}','{f.TenantId}','{created.Id}','QA','ZONE','QA');
            INSERT INTO parking_slots(tenant_id,site_id,spatial_unit_id,slot_code,supported_vehicle_type)
                VALUES ('{f.TenantId}','{created.Id}','{unit}','Q1','CAR');
            """);
        await Assert.ThrowsAsync<StructureException>(() => new DiscoveryCatalogueStore(f.DataSource, prod).Publish(approval, fields, default));
        await Assert.ThrowsAsync<StructureException>(() => store.Publish(approval with { TenantId = Guid.NewGuid() }, fields, default));
        await Assert.ThrowsAsync<StructureException>(() => store.Publish(approval with { AdditionalSiteOwnerId = Guid.NewGuid() }, fields, default));
        await Assert.ThrowsAsync<StructureException>(() => store.Publish(approval, fields with { SupportedVehicleTypes = ["MOTORCYCLE"] }, default));
        await Assert.ThrowsAsync<StructureException>(() => store.Publish(approval, fields with { Address = "Old address" }, default));
        await store.Publish(approval, fields, default);
        var first = await store.List(filter, null, default);
        var published = Assert.Single(first.Items);
        Assert.Equal(created.Id, published.SiteId);
        await store.Publish(approval, fields, default);
        var second = await store.List(filter, null, default);
        Assert.NotEqual(first.CatalogueVersion, second.CatalogueVersion);
        Assert.NotEqual(published.ConfigurationVersion, Assert.Single(second.Items).ConfigurationVersion);
        await f.ExecuteAsync($"UPDATE parking_sites SET address='Changed' WHERE id='{created.Id}'");
        Assert.Empty((await store.List(filter, null, default)).Items);
        await f.ExecuteAsync($"UPDATE parking_sites SET status='INACTIVE' WHERE id='{created.Id}'");
        Assert.Empty(await directory.ValidateSitesAsync(query, default));
        await Assert.ThrowsAsync<StructureException>(() => store.Publish(approval, fields with { Address = "Changed" }, default));
        await f.ExecuteAsync($"UPDATE parking_sites SET status='ACTIVE',deleted_at=now() WHERE id='{created.Id}'");
        Assert.Empty(await directory.ValidateSitesAsync(query, default));
        await Assert.ThrowsAsync<StructureException>(() => store.Publish(approval, fields with { Address = "Changed" }, default));

        // The original site's receipt remains sufficient for the existing production publication path.
        await f.ExecuteAsync($"UPDATE parking_sites SET latitude=10,longitude=106 WHERE id='{f.TenantId}'");
        var initial = new ApprovedSite(f.TenantId, f.TenantId, "outdoor");
        var production = new DiscoveryCatalogueStore(f.DataSource, prod);
        await production.Publish(initial, fields with { Name = "Initial", Address = "Initial address" }, default);
        Assert.Equal(f.TenantId, Assert.Single((await production.List(filter, null, default)).Items).SiteId);
    }
}
