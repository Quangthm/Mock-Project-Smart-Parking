using System.Text.Json;
using System.Text.RegularExpressions;
using MassTransit;
using MassTransit.EntityFrameworkCoreIntegration;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using RabbitMQ.Client;
using SmartParking.Contracts.Facility;
using SmartParking.FacilityService.Application;
using SmartParking.FacilityService.Application.Common.Interfaces.Persistence;
using SmartParking.FacilityService.Application.Common.Interfaces.Services;
using SmartParking.FacilityService.Domain;
using SmartParking.FacilityService.Infrastructure.Messaging;
using SmartParking.FacilityService.Persistence;
using SmartParking.OperationService.Application.Common.Interfaces.Services;
using SmartParking.OperationService.Infrastructure.Messaging;
using SmartParking.OperationService.Infrastructure.Reservations;
using SmartParking.FacilityService.Tests.TestDoubles;
using OpsOutboxMessage = SmartParking.OperationService.Application.Common.Interfaces.Services.OutboxMessage;

namespace SmartParking.FacilityService.Tests;

[Collection("FacilityRabbitMqOutbox")]
public sealed partial class FacilityLayoutOutboxTests
{
    private static readonly HashSet<string> ProtectedDatabases = new(StringComparer.OrdinalIgnoreCase)
    {
        "smartpark_facility",
        "smartpark_operations",
        "smartpark_user",
        "smartpark_payment",
        "smartpark_notification",
        "postgres",
        "template0",
        "template1"
    };

    [GeneratedRegex("^facility_outbox_test_[0-9a-f]{32}$", RegexOptions.CultureInvariant)]
    private static partial Regex IsolatedDbNamePattern();

    [Fact]
    public void ParkingDbContextModel_IncludesMassTransitOutboxEntitiesAndDerivedScript()
    {
        var options = new DbContextOptionsBuilder<ParkingDbContext>()
            .UseNpgsql("Host=localhost;Database=facility_outbox_model_test")
            .Options;
        using var context = new ParkingDbContext(options);

        var inbox = context.Model.FindEntityType(typeof(InboxState));
        var outbox = context.Model.FindEntityType(typeof(OutboxState));
        var message = context.Model.FindEntityType(typeof(MassTransit.EntityFrameworkCoreIntegration.OutboxMessage));

        Assert.NotNull(inbox);
        Assert.NotNull(outbox);
        Assert.NotNull(message);
        Assert.Equal("InboxState", inbox!.GetTableName());
        Assert.Equal("OutboxState", outbox!.GetTableName());
        Assert.Equal("OutboxMessage", message!.GetTableName());
        Assert.Contains(message.GetForeignKeys(), fk => fk.PrincipalEntityType == outbox);
        Assert.Contains(message.GetForeignKeys(), fk => fk.PrincipalEntityType == inbox);

        var script = context.Database.GenerateCreateScript();
        Assert.Contains("CREATE TABLE \"InboxState\"", script, StringComparison.Ordinal);
        Assert.Contains("CREATE TABLE \"OutboxState\"", script, StringComparison.Ordinal);
        Assert.Contains("CREATE TABLE \"OutboxMessage\"", script, StringComparison.Ordinal);

        var sqlPath = Path.Combine(FindRepositoryRoot(), "scripts", "database", "integration", "facility-transactional-outbox.sql");
        Assert.True(File.Exists(sqlPath), $"Missing reviewable SQL file at {sqlPath}");
        var sql = File.ReadAllText(sqlPath);
        var canonical = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "scripts", "database", "microservices", "02-facility-service-db.sql"));
        Assert.Contains("SET LOCAL lock_timeout = '5s';", sql, StringComparison.Ordinal);
        Assert.Contains("SET LOCAL statement_timeout = '30s';", sql, StringComparison.Ordinal);
        foreach (var expectedToken in new[]
        {
            "\"InboxState\"",
            "\"OutboxState\"",
            "\"OutboxMessage\"",
            "\"PK_InboxState\"",
            "\"AK_InboxState_MessageId_ConsumerId\"",
            "\"PK_OutboxState\"",
            "\"PK_OutboxMessage\"",
            "\"FK_OutboxMessage_InboxState_InboxMessageId_InboxConsumerId\"",
            "\"FK_OutboxMessage_OutboxState_OutboxId\"",
            "\"IX_InboxState_Delivered\"",
            "\"IX_OutboxMessage_EnqueueTime\"",
            "\"IX_OutboxMessage_ExpirationTime\"",
            "\"IX_OutboxMessage_InboxMessageId_InboxConsumerId_SequenceNumber\"",
            "\"IX_OutboxMessage_OutboxId_SequenceNumber\"",
            "\"IX_OutboxState_Created\""
        })
        {
            Assert.Contains(expectedToken, script, StringComparison.Ordinal);
            Assert.Contains(expectedToken, sql, StringComparison.Ordinal);
            Assert.Contains(expectedToken, canonical, StringComparison.Ordinal);
        }
    }

    [StructureRabbitMqFact, Trait("Category", "Postgres"), Trait("Category", "RabbitMQ")]
    public async Task IsolatedPostgresAndRabbitMq_DrainsOutboxViaOperationsRelay_AndRecoversAfterOutage()
    {
        var admin = Environment.GetEnvironmentVariable("SMARTPARK_STRUCTURE_TEST_CONNECTION")!;
        var rabbitConn = Environment.GetEnvironmentVariable("SMARTPARK_RABBITMQ_TEST_CONNECTION")!;
        var dbName = CreateValidatedTestDbName();
        ValidateLocalIsolatedTarget(admin, dbName);

        var testQueueName = "smartpark-operation-layout-invalidated-v1-test-" + Guid.NewGuid().ToString("N");
        await using var adminConn = new NpgsqlConnection(admin);
        await adminConn.OpenAsync();
        await new NpgsqlCommand($"CREATE DATABASE {dbName}", adminConn).ExecuteNonQueryAsync();
        var connString = new NpgsqlConnectionStringBuilder(admin) { Database = dbName }.ConnectionString;
        NpgsqlDataSource? dataSource = null;
        try
        {
            dataSource = NpgsqlDataSource.Create(connString);
            var root = FindRepositoryRoot();
            await ExecuteSqlFilesAsync(dataSource, root,
                "scripts/database/microservices/02-facility-service-db.sql",
                "scripts/database/microservices/03a-parking-structure-ops-service-db.sql",
                "scripts/database/integration/facility-transactional-outbox.sql");

            var (tenantId, siteId, _, _) = await SeedSingleSlotAsync(dataSource);
            var broadcasts = new List<OpsOutboxMessage>();
            await using var opsProvider1 = BuildOperationsRelayProvider(rabbitConn, testQueueName, broadcasts);
            await StartHostedServicesAsync(opsProvider1);
            await WaitForBusHealthyAsync(opsProvider1);

            try
            {
                // Stage a Facility refresh while delivery is disabled to simulate queued backlog during delivery pause/outage.
                await using (var offlineFacility = BuildFacilityServiceProvider(dataSource, outboxDeliveryEnabled: false, rabbitMqConnection: rabbitConn))
                using (var scope = offlineFacility.CreateScope())
                {
                    await StageLayoutRefreshAsync(scope.ServiceProvider, tenantId, siteId);
                }

                // Start live Facility delivery host; backlog drains via RabbitMQ into Operations LayoutInvalidatedConsumer -> SignalR broadcaster.
                await using (var liveFacility = BuildFacilityServiceProvider(dataSource, outboxDeliveryEnabled: true, rabbitMqConnection: rabbitConn))
                {
                    await StartHostedServicesAsync(liveFacility);
                    try
                    {
                        await WaitUntilAsync(async () =>
                        {
                            var remaining = await CountOutboxMessagesAsync(dataSource);
                            return remaining == 0 && broadcasts.Count >= 1;
                        }, TimeSpan.FromSeconds(15), "Expected Facility outbox message to drain through RabbitMQ to Operations broadcaster.");

                        var first = Assert.Single(broadcasts);
                        Assert.Equal("SnapshotRequired", first.EventType);
                        Assert.Equal(siteId, first.SiteId);
                        Assert.Contains("full-layout", first.Payload, StringComparison.Ordinal);
                        Assert.Contains("capacity-summary", first.Payload, StringComparison.Ordinal);
                    }
                    finally
                    {
                        await StopHostedServicesAsync(liveFacility);
                    }
                }

                // Simulate Operations consumer restart/outage while Facility commits a refresh and delivers to durable queue.
                await StopHostedServicesAsync(opsProvider1);
            }
            finally
            {
                await StopHostedServicesAsync(opsProvider1);
            }

            await using (var liveFacility2 = BuildFacilityServiceProvider(dataSource, outboxDeliveryEnabled: true, rabbitMqConnection: rabbitConn))
            {
                await StartHostedServicesAsync(liveFacility2);
                try
                {
                    using var scope = liveFacility2.CreateScope();
                    await StageLayoutRefreshAsync(scope.ServiceProvider, tenantId, siteId);

                    await WaitUntilAsync(async () => await CountOutboxMessagesAsync(dataSource) == 0,
                        TimeSpan.FromSeconds(15),
                        "Expected the Facility outbox row to drain to RabbitMQ durable queue while Operations consumer was offline.");
                }
                finally
                {
                    await StopHostedServicesAsync(liveFacility2);
                }
            }

            // Bring Operations relay back online bound to the same durable test queue -> redelivers buffered event.
            var recoveredBroadcasts = new List<OpsOutboxMessage>();
            await using var opsProvider2 = BuildOperationsRelayProvider(rabbitConn, testQueueName, recoveredBroadcasts);
            await StartHostedServicesAsync(opsProvider2);
            try
            {
                await WaitUntilAsync(() => Task.FromResult(recoveredBroadcasts.Count >= 1),
                    TimeSpan.FromSeconds(15),
                    "Expected durable RabbitMQ queue to deliver buffered layout invalidation upon Operations relay restart.");

                var recovered = Assert.Single(recoveredBroadcasts);
                Assert.Equal("SnapshotRequired", recovered.EventType);
                Assert.Equal(siteId, recovered.SiteId);
                Assert.Contains("full-layout", recovered.Payload, StringComparison.Ordinal);
                Assert.Contains("capacity-summary", recovered.Payload, StringComparison.Ordinal);
            }
            finally
            {
                await StopHostedServicesAsync(opsProvider2);
            }
        }
        finally
        {
            await DeleteTestQueueIfExistsAsync(rabbitConn, testQueueName);
            await CleanupIsolatedDatabaseAsync(adminConn, dataSource, connString, dbName);
        }
    }

    private static async Task StageLayoutRefreshAsync(IServiceProvider services, Guid tenantId, Guid siteId)
    {
        var unitOfWork = services.GetRequiredService<IUnitOfWork>();
        var publisher = services.GetRequiredService<ILayoutInvalidationPublisher>();
        await using var transaction = await unitOfWork.BeginTransactionAsync();
        await publisher.StageAsync(tenantId, siteId, [LayoutInvalidationResources.FullLayout, LayoutInvalidationResources.CapacitySummary]);
        await unitOfWork.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    private static string CreateValidatedTestDbName() => "facility_outbox_test_" + Guid.NewGuid().ToString("N");

    private static void ValidateLocalIsolatedTarget(string adminConnectionString, string dbName)
    {
        if (!IsolatedDbNamePattern().IsMatch(dbName) || ProtectedDatabases.Contains(dbName))
            throw new InvalidOperationException($"Refusing unsafe test database name '{dbName}'.");

        var builder = new NpgsqlConnectionStringBuilder(adminConnectionString);
        var host = (builder.Host ?? string.Empty).Trim();
        var allowedHosts = new[] { "127.0.0.1", "localhost", "::1" };
        if (!allowedHosts.Contains(host, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Refusing non-local PostgreSQL host '{host}' for isolated tests.");
    }

    private static async Task ExecuteSqlFilesAsync(NpgsqlDataSource dataSource, string root, params string[] relativePaths)
    {
        foreach (var relativePath in relativePaths)
        {
            await using var conn = await dataSource.OpenConnectionAsync();
            var sql = await File.ReadAllTextAsync(Path.Combine(root, relativePath));
            await new NpgsqlCommand(sql, conn).ExecuteNonQueryAsync();
        }
    }

    private static async Task<(Guid TenantId, Guid SiteId, Guid UnitId, Guid SlotId)> SeedSingleSlotAsync(NpgsqlDataSource dataSource)
    {
        var tenantId = Guid.NewGuid();
        var siteId = Guid.NewGuid();
        var unitId = Guid.NewGuid();
        var slotId = Guid.NewGuid();
        await using var seedConn = await dataSource.OpenConnectionAsync();
        await new NpgsqlCommand($"""
            INSERT INTO tenants(id, code, name, contact_email, contact_phone, status)
            VALUES ('{tenantId}', 'T1', 'Tenant 1', 't1@example.com', '0000000000', 'ACTIVE');
            INSERT INTO parking_sites(id, tenant_id, site_code, name, address, status)
            VALUES ('{siteId}', '{tenantId}', 'S1', 'Site 1', 'Address 1', 'ACTIVE');
            INSERT INTO spatial_units(id, tenant_id, site_id, path, unit_type, name, max_capacity)
            VALUES ('{unitId}', '{tenantId}', '{siteId}', '/A', 'ZONE', 'Zone A', 10);
            INSERT INTO parking_slots(id, tenant_id, site_id, spatial_unit_id, slot_code, supported_vehicle_type, slot_type, physical_state)
            VALUES ('{slotId}', '{tenantId}', '{siteId}', '{unitId}', 'A01', 'CAR', 'STANDARD', 'AVAILABLE');
            """, seedConn).ExecuteNonQueryAsync();
        return (tenantId, siteId, unitId, slotId);
    }

    private static ServiceProvider BuildFacilityServiceProvider(
        NpgsqlDataSource dataSource,
        bool outboxDeliveryEnabled,
        string? rabbitMqConnection)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(TimeProvider.System);
        services.AddDbContext<ParkingDbContext>(options => options.UseNpgsql(dataSource));
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddApplicationServices();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Messaging:LayoutOutboxEnabled"] = "true",
                ["Messaging:OutboxDeliveryEnabled"] = outboxDeliveryEnabled ? "true" : "false",
                ["RabbitMq:ConnectionString"] = rabbitMqConnection ?? "amqp://offline:offline@127.0.0.1:1/smartpark"
            })
            .Build();
        services.AddFacilityMessaging(config);
        return services.BuildServiceProvider();
    }

    private static ServiceProvider BuildOperationsRelayProvider(
        string rabbitMqConnection,
        string queueName,
        List<OpsOutboxMessage> broadcasts)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IRealtimeLayoutBroadcaster>(new ThreadSafeRecordingBroadcaster(broadcasts));
        services.AddMassTransit(registration =>
        {
            registration.AddConsumer<LayoutInvalidatedConsumer>();
            registration.UsingRabbitMq((context, bus) =>
            {
                bus.Host(new Uri(rabbitMqConnection));
                bus.Message<FacilityLayoutInvalidatedMessage>(message =>
                    message.SetEntityName(FacilityLayoutInvalidationTopology.ExchangeName));
                bus.ReceiveEndpoint(queueName, endpoint =>
                    endpoint.ConfigureConsumer<LayoutInvalidatedConsumer>(context));
            });
        });
        return services.BuildServiceProvider();
    }

    private static async Task StartHostedServicesAsync(IServiceProvider provider)
    {
        foreach (var service in provider.GetServices<IHostedService>())
            await service.StartAsync(CancellationToken.None);
    }

    private static async Task StopHostedServicesAsync(IServiceProvider provider)
    {
        foreach (var service in provider.GetServices<IHostedService>().Reverse())
        {
            try { await service.StopAsync(CancellationToken.None); }
            catch { /* Best-effort host shutdown during test teardown. */ }
        }
    }

    private static async Task WaitForBusHealthyAsync(IServiceProvider provider)
    {
        var bus = provider.GetRequiredService<IBusControl>();
        await WaitUntilAsync(() => Task.FromResult(bus.CheckHealth().Status == BusHealthStatus.Healthy),
            TimeSpan.FromSeconds(15),
            "Expected MassTransit RabbitMQ bus to become healthy.");
    }

    private static async Task<long> CountOutboxMessagesAsync(NpgsqlDataSource dataSource)
    {
        await using var conn = await dataSource.OpenConnectionAsync();
        return Convert.ToInt64(await new NpgsqlCommand("SELECT count(*) FROM \"OutboxMessage\"", conn).ExecuteScalarAsync());
    }

    private static async Task WaitUntilAsync(Func<Task<bool>> condition, TimeSpan timeout, string failureMessage)
    {
        var deadline = DateTimeOffset.UtcNow + timeout;
        while (DateTimeOffset.UtcNow < deadline)
        {
            if (await condition()) return;
            await Task.Delay(150);
        }
        Assert.Fail(failureMessage);
    }

    private static async Task DeleteTestQueueIfExistsAsync(string rabbitMqConnection, string queueName)
    {
        if (!queueName.StartsWith("smartpark-operation-layout-invalidated-v1-test-", StringComparison.Ordinal))
            return;
        try
        {
            var factory = new ConnectionFactory { Uri = new Uri(rabbitMqConnection) };
            await using var conn = await factory.CreateConnectionAsync();
            await using var channel = await conn.CreateChannelAsync();
            await channel.QueueDeleteAsync(queueName, ifUnused: false, ifEmpty: false);
            await channel.ExchangeDeleteAsync(queueName, ifUnused: false);
        }
        catch
        {
            // Ignore cleanup failure when RabbitMQ is unavailable during teardown.
        }
    }

    private static async Task CleanupIsolatedDatabaseAsync(
        NpgsqlConnection adminConn,
        NpgsqlDataSource? dataSource,
        string connString,
        string dbName)
    {
        if (dataSource is not null)
            await dataSource.DisposeAsync();
        await using (var poolConn = new NpgsqlConnection(connString))
            NpgsqlConnection.ClearPool(poolConn);
        await new NpgsqlCommand($"DROP DATABASE IF EXISTS {dbName} WITH (FORCE)", adminConn).ExecuteNonQueryAsync();
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "SmartParking.slnx")))
                return directory.FullName;
            directory = directory.Parent;
        }
        throw new InvalidOperationException("Repository root not found.");
    }

    [Fact]
    public async Task MassTransitLayoutInvalidationPublisher_EnforcesWhitelistAndNonEmptyIds()
    {
        var endpoint = new RecordingPublishEndpoint();
        var publisher = new MassTransitLayoutInvalidationPublisher(endpoint);
        var tenantId = Guid.NewGuid();
        var siteId = Guid.NewGuid();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            publisher.StageAsync(Guid.Empty, siteId, [LayoutInvalidationResources.FullLayout]));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            publisher.StageAsync(tenantId, Guid.Empty, [LayoutInvalidationResources.FullLayout]));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            publisher.StageAsync(tenantId, siteId, ["bookings", "unknown"]));

        await publisher.StageAsync(
            tenantId,
            siteId,
            [LayoutInvalidationResources.FullLayout, "bookings", LayoutInvalidationResources.CapacitySummary, LayoutInvalidationResources.FullLayout]);

        var published = Assert.Single(endpoint.Published);
        Assert.NotEqual(Guid.Empty, published.EventId);
        Assert.Equal(LayoutInvalidationResources.CurrentSchemaVersion, published.SchemaVersion);
        Assert.Equal(tenantId, published.TenantId);
        Assert.Equal(siteId, published.SiteId);
        Assert.Equal([LayoutInvalidationResources.FullLayout, LayoutInvalidationResources.CapacitySummary], published.AffectedResources);
    }
}
