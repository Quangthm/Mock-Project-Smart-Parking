using MassTransit;
using MassTransit.EntityFrameworkCoreIntegration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SmartParking.Contracts.Facility;
using SmartParking.FacilityService.Application.Common.Interfaces.Persistence;
using SmartParking.FacilityService.Application.Common.Interfaces.Services;
using SmartParking.FacilityService.Application.Common.Synchronization;
using SmartParking.FacilityService.Domain;
using SmartParking.FacilityService.Infrastructure.Messaging;
using SmartParking.FacilityService.Persistence;
using SmartParking.FacilityService.Tests.TestDoubles;

namespace SmartParking.FacilityService.Tests;

public sealed class FacilityOutboxMessagingTests
{
    [Fact]
    public async Task AddFacilityMessaging_WithLayoutOutboxDisabled_StillRegistersRequiredPublishersAndEfOutbox()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<ParkingDbContext>(options =>
            options.UseNpgsql("Host=localhost;Port=1;Database=unused;Username=unused;Password=unused"));

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Messaging:LayoutOutboxEnabled"] = "false"
            })
            .Build();

        services.AddFacilityMessaging(configuration);

        Assert.Contains(services, d =>
            d.ServiceType == typeof(IBusControl) ||
            d.ServiceType == typeof(IPublishEndpoint));
        Assert.Contains(services, d =>
            d.ServiceType.Name.Contains("Outbox", StringComparison.Ordinal));

        await using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        Assert.IsType<MassTransitFacilityMaintenancePublisher>(
            scope.ServiceProvider.GetRequiredService<IFacilityMaintenancePublisher>());
        Assert.IsType<MassTransitFacilityCapacityRestrictionPublisher>(
            scope.ServiceProvider.GetRequiredService<IFacilityCapacityRestrictionPublisher>());
        Assert.IsType<MassTransitFacilityStructurePublisher>(
            scope.ServiceProvider.GetRequiredService<IFacilityStructurePublisher>());
        Assert.IsType<NoOpLayoutInvalidationPublisher>(
            scope.ServiceProvider.GetRequiredService<ILayoutInvalidationPublisher>());
    }

    [Fact]
    public async Task AddFacilityMessaging_WithLayoutOutboxDisabledAndRabbitMqConfigured_StillRegistersRequiredPublishersAndEfOutbox()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<ParkingDbContext>(options =>
            options.UseNpgsql("Host=localhost;Port=1;Database=unused;Username=unused;Password=unused"));

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Messaging:LayoutOutboxEnabled"] = "false",
                ["Messaging:OutboxDeliveryEnabled"] = "false",
                ["RabbitMq:ConnectionString"] = "amqp://user:pass@127.0.0.1:5672/smartpark"
            })
            .Build();

        services.AddFacilityMessaging(configuration);

        await using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        Assert.IsType<MassTransitFacilityMaintenancePublisher>(
            scope.ServiceProvider.GetRequiredService<IFacilityMaintenancePublisher>());
        Assert.IsType<MassTransitFacilityCapacityRestrictionPublisher>(
            scope.ServiceProvider.GetRequiredService<IFacilityCapacityRestrictionPublisher>());
        Assert.IsType<MassTransitFacilityStructurePublisher>(
            scope.ServiceProvider.GetRequiredService<IFacilityStructurePublisher>());
        Assert.IsType<NoOpLayoutInvalidationPublisher>(
            scope.ServiceProvider.GetRequiredService<ILayoutInvalidationPublisher>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IPublishEndpoint>());
    }

    [Theory]
    [InlineData("true", null)]
    [InlineData("false", "true")]
    public void AddFacilityMessaging_ThrowsWhenBrokerDeliveryOrLayoutOutboxEnabledWithoutCredentials(
        string layoutOutboxEnabled,
        string? outboxDeliveryEnabled)
    {
        var values = new Dictionary<string, string?>
        {
            ["Messaging:LayoutOutboxEnabled"] = layoutOutboxEnabled
        };
        if (outboxDeliveryEnabled is not null)
            values["Messaging:OutboxDeliveryEnabled"] = outboxDeliveryEnabled;

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(values)
            .Build();

        var services = new ServiceCollection();
        Assert.Throws<InvalidOperationException>(() => services.AddFacilityMessaging(configuration));
    }

    [Fact]
    public async Task FacilityOutboxTransaction_RequireOutboxTrue_FailsClosedWhenDbContextIsNull()
    {
        await using var source = NpgsqlDataSource.Create("Host=127.0.0.1;Port=1;Database=unused;Username=unused;Password=unused");
        var txType = typeof(ParkingDbContext).Assembly.GetType(
            "SmartParking.FacilityService.Persistence.FacilityOutboxTransaction", throwOnError: true)!;
        var beginAsync = txType.GetMethod("BeginAsync")!;

        var error = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            var task = (Task)beginAsync.Invoke(null, [source, null, CancellationToken.None, true])!;
            await task;
        });

        Assert.Contains("ParkingDbContext", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task StructureEditSession_WhenOutboxStagingThrows_DoesNotMarkCommittedAndDisposesEditRollback()
    {
        var owner = new OwnerScope(Guid.NewGuid(), Guid.NewGuid());
        var structure = new ParkingStructure(
            new SiteProfile(Guid.NewGuid(), owner.TenantId, "ROLL", "Rollback Site", "Address", null, null, true, 0));
        var edit = new ThrowingOutboxEdit(structure);
        var repo = new StubEditRepository(edit);
        var handlers = new StructureEditHandlers(repo, new AllowOwnerAuthorizer(), new AllowOperatorAuthorizer());

        await using (var session = await handlers.BeginEditAsync(owner, structure.Site.Id, CancellationToken.None))
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => session.CommitAsync(CancellationToken.None));
            Assert.Equal(1, edit.CommitAttempts);
            Assert.Equal(0, edit.DisposeCalls);
        }

        Assert.Equal(1, edit.DisposeCalls);
    }

    [Fact]
    public async Task MassTransitFacilityStructurePublisher_ValidatesContractInvariantsAndPublishesValidMessage()
    {
        var endpoint = new RecordingPublishEndpoint();
        var publisher = new MassTransitFacilityStructurePublisher(endpoint);

        var valid = new FacilityStructureChangedV1(
            SchemaVersion: FacilityStructureTopology.CurrentSchemaVersion,
            EventId: Guid.NewGuid(),
            ChangeId: Guid.NewGuid(),
            OperationId: Guid.NewGuid(),
            TenantId: Guid.NewGuid(),
            SiteId: Guid.NewGuid(),
            OccurredAtUtc: DateTimeOffset.UtcNow,
            ConfigurationVersionBefore: null,
            ConfigurationVersionAfter: null,
            ConfigurationAfterNullReason: "SITE_NOT_PUBLISHED_IN_DISCOVERY",
            Resources:
            [
                new FacilityStructureResourceChangeV1(
                    Guid.NewGuid(), "ADDED", Guid.NewGuid(), "CAR", "OPERATIONAL", false, false)
            ],
            RemovedUnitIds: [],
            RestrictionEventIds: [],
            ResourceEvidenceComplete: true);

        await Assert.ThrowsAsync<ArgumentException>(() => publisher.StageChangedAsync(valid with { SchemaVersion = 2 }));
        await Assert.ThrowsAsync<ArgumentException>(() => publisher.StageChangedAsync(valid with { EventId = Guid.Empty }));
        await Assert.ThrowsAsync<ArgumentException>(() => publisher.StageChangedAsync(valid with { ChangeId = Guid.Empty }));
        await Assert.ThrowsAsync<ArgumentException>(() => publisher.StageChangedAsync(valid with { OperationId = Guid.Empty }));
        await Assert.ThrowsAsync<ArgumentException>(() => publisher.StageChangedAsync(valid with { TenantId = Guid.Empty }));
        await Assert.ThrowsAsync<ArgumentException>(() => publisher.StageChangedAsync(valid with { SiteId = Guid.Empty }));
        await Assert.ThrowsAsync<ArgumentException>(() => publisher.StageChangedAsync(valid with { ResourceEvidenceComplete = false }));
        await Assert.ThrowsAsync<ArgumentException>(() => publisher.StageChangedAsync(valid with { ConfigurationAfterNullReason = " " }));
        await Assert.ThrowsAsync<ArgumentException>(() => publisher.StageChangedAsync(valid with
        {
            ConfigurationVersionAfter = Guid.NewGuid(),
            ConfigurationAfterNullReason = "SHOULD_BE_NULL"
        }));
        await Assert.ThrowsAsync<ArgumentException>(() => publisher.StageChangedAsync(valid with
        {
            Resources = [new FacilityStructureResourceChangeV1(Guid.NewGuid(), "INVALID", Guid.NewGuid(), "CAR", "OPERATIONAL", false, false)]
        }));
        await Assert.ThrowsAsync<ArgumentException>(() => publisher.StageChangedAsync(valid with
        {
            Resources = [new FacilityStructureResourceChangeV1(Guid.NewGuid(), "REMOVED", Guid.NewGuid(), "CAR", "OPERATIONAL", false, false)]
        }));
        var dupId = Guid.NewGuid();
        await Assert.ThrowsAsync<ArgumentException>(() => publisher.StageChangedAsync(valid with
        {
            RemovedUnitIds = [dupId, dupId]
        }));

        await publisher.StageChangedAsync(valid, CancellationToken.None);

        var published = Assert.Single(endpoint.StructureChanged);
        Assert.Equal(valid.EventId, published.EventId);
        Assert.Equal(valid.ChangeId, published.ChangeId);
    }

    [Fact]
    public void ParkingStructureEdit_CollectMembershipUpdates_DoesNotOverwriteSlotPhysicalState()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "SmartParking.slnx")))
            dir = dir.Parent;

        Assert.NotNull(dir);
        var editPath = Path.Combine(
            dir!.FullName,
            "src", "Services", "FacilityService", "SmartParking.FacilityService.Persistence", "ParkingStructureEdit.cs");
        var source = File.ReadAllText(editPath);

        var startIndex = source.IndexOf("CollectMembershipUpdatesAsync(", StringComparison.Ordinal);
        Assert.True(startIndex >= 0, "CollectMembershipUpdatesAsync method not found in ParkingStructureEdit.cs.");
        var endIndex = source.IndexOf("private async Task<List<string>> LoadUnitPathsAsync", startIndex, StringComparison.Ordinal);
        Assert.True(endIndex > startIndex, "Unable to bound CollectMembershipUpdatesAsync method body.");

        var methodBody = source[startIndex..endIndex];
        Assert.Contains("UPDATE structure_emergency_restrictions SET affected_slot_ids", methodBody, StringComparison.Ordinal);
        Assert.Contains("new FacilityCapacityRestrictedV1(", methodBody, StringComparison.Ordinal);
        Assert.DoesNotContain("UPDATE parking_slots", methodBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("physical_state", methodBody, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task PostgresEmergencyRestrictionStore_WritePaths_FailClosedWhenDbContextIsNull()
    {
        await using var source = NpgsqlDataSource.Create("Host=127.0.0.1;Port=1;Database=unused;Username=unused;Password=unused");
        var store = new PostgresEmergencyRestrictionStore(source, context: null);

        var createError = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.CreateAsync(
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                "OWNER",
                EmergencyRestrictionRules.ForcedMaintenanceMode,
                EmergencyRestrictionRules.SiteScope,
                null,
                null,
                "Emergency inspection",
                null,
                CancellationToken.None));
        Assert.Contains("ParkingDbContext", createError.Message, StringComparison.Ordinal);

        var releaseError = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.ReleaseAsync(
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                "OWNER",
                CancellationToken.None));
        Assert.Contains("ParkingDbContext", releaseError.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PostgresMaintenanceWindowStore_WritePaths_FailClosedWhenDbContextIsNull()
    {
        await using var source = NpgsqlDataSource.Create("Host=127.0.0.1;Port=1;Database=unused;Username=unused;Password=unused");
        var store = new PostgresMaintenanceWindowStore(source, context: null);
        var owner = new OwnerScope(Guid.NewGuid(), Guid.NewGuid());
        var start = DateTime.UtcNow.AddHours(1);
        var end = start.AddHours(2);

        var createError = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.CreateAsync(owner, Guid.NewGuid(), start, end, "Scheduled maintenance", CancellationToken.None));
        Assert.Contains("ParkingDbContext", createError.Message, StringComparison.Ordinal);

        var extendError = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.ExtendAsync(owner, Guid.NewGuid(), Guid.NewGuid(), end.AddHours(1), CancellationToken.None));
        Assert.Contains("ParkingDbContext", extendError.Message, StringComparison.Ordinal);

        var cancelError = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.CancelAsync(owner, Guid.NewGuid(), Guid.NewGuid(), CancellationToken.None));
        Assert.Contains("ParkingDbContext", cancelError.Message, StringComparison.Ordinal);
    }

    private sealed class StubEditRepository(IParkingStructureEdit edit) : IParkingStructureRepository
    {
        public Task<IReadOnlyList<SiteProfile>> ListAsync(OwnerScope owner, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
        public Task<ParkingStructure> ReadAsync(OwnerScope owner, Guid siteId, CommitmentSnapshot? snapshot, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
        public Task<SiteProfile> CreateAsync(OwnerScope owner, SiteProfile site, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
        public Task<IParkingStructureEdit> BeginEditAsync(OwnerScope owner, Guid siteId, Guid? operationId, CancellationToken cancellationToken) =>
            Task.FromResult(edit);
    }

    private sealed class AllowOwnerAuthorizer : IOwnerAuthorizer
    {
        public Task<bool> IsOwnerAsync(OwnerScope owner, CancellationToken cancellationToken) => Task.FromResult(true);
    }

    private sealed class AllowOperatorAuthorizer : ISlotOperatorAuthorizer
    {
        public Task<OwnerScope> ScopeAsync(Guid siteId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<bool> IsAuthorizedAsync(OwnerScope actor, Guid siteId, CancellationToken cancellationToken) => Task.FromResult(true);
    }

    private sealed class ThrowingOutboxEdit(ParkingStructure structure) : IParkingStructureEdit
    {
        public ParkingStructure Structure => structure;
        public int CommitAttempts { get; private set; }
        public int DisposeCalls { get; private set; }

        public Task CommitAsync(Guid? markedSlot, string? reason, CancellationToken cancellationToken)
        {
            CommitAttempts++;
            throw new InvalidOperationException("Simulated outbox staging failure.");
        }

        public ValueTask DisposeAsync()
        {
            DisposeCalls++;
            return ValueTask.CompletedTask;
        }
    }
}
