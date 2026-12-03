using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using MassTransit;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using RabbitMQ.Client;
using SmartParking.Contracts.Facility;
using SmartParking.FacilityService.Application;
using SmartParking.FacilityService.Application.Common.Interfaces.Persistence;
using SmartParking.FacilityService.Application.Common.Interfaces.Services;
using SmartParking.FacilityService.Application.Common.Security;
using SmartParking.FacilityService.Application.Reservations;
using SmartParking.FacilityService.Application.Usecases.Occupancy.Commands.ApplyOccupancyProjection;
using SmartParking.FacilityService.Domain;
using SmartParking.FacilityService.Infrastructure;
using SmartParking.FacilityService.Infrastructure.Messaging;
using SmartParking.FacilityService.Persistence;
using SmartParking.OperationService.Application.Common.Interfaces.Services;
using SmartParking.OperationService.Infrastructure.Reservations;
using SmartParking.FacilityService.Tests.TestDoubles;
using OpsOutboxMessage = SmartParking.OperationService.Application.Common.Interfaces.Services.OutboxMessage;

namespace SmartParking.FacilityService.Tests;

[Collection("FacilityRabbitMqOutbox")]
public sealed class FacilitySlice3WriterOutboxTests
{
    [StructurePostgresFact, Trait("Category", "Postgres")]
    public async Task StructureRepository_CreateCommitRollbackAndNoOp_MatchOutboxContract()
    {
        await using var env = await FacilitySlice3IsolatedDatabaseEnv.CreateAsync();
        await using var provider = env.BuildProvider(outboxDeliveryEnabled: false, rabbitMqConnection: null);

        var owner = new OwnerScope(env.ActorId, env.TenantId);

        // 1. CreateAsync captures FacilityStructureChangedV1 + LayoutInvalidatedV1 atomically.
        var createdSite = new SiteProfile(Guid.NewGuid(), env.TenantId, "S3CR", "Slice 3 Site", "1 Test St", null, null, true, 0);
        using (var scope = provider.CreateScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<IParkingStructureRepository>();
            await repo.CreateAsync(owner, createdSite, CancellationToken.None);
        }

        Assert.Equal(2L, await env.CountOutboxMessagesAsync());
        var createRow = await env.ReadLatestOutboxAsync();
        AssertValidLayoutBody(createRow.Body, env.TenantId, createdSite.Id,
            [LayoutInvalidationResources.Structure, LayoutInvalidationResources.FullLayout, LayoutInvalidationResources.CapacitySummary]);

        // 2. Rollback (BeginEdit + AddUnit disposed without CommitAsync) captures neither unit nor outbox.
        using (var scope = provider.CreateScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<IParkingStructureRepository>();
            await using var edit = await repo.BeginEditAsync(owner, createdSite.Id, null, CancellationToken.None);
            edit.Structure.AddUnit(UnitType.ZONE, "Z_ROLLBACK");
        }

        Assert.Equal(2L, await env.CountOutboxMessagesAsync());
        Assert.Equal(0L, await env.ScalarLongAsync($"SELECT count(*) FROM spatial_units WHERE site_id = '{createdSite.Id}'"));

        // 3. Committed edit captures state + FacilityStructureChangedV1 + LayoutInvalidatedV1 atomically.
        Guid zoneId;
        using (var scope = provider.CreateScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<IParkingStructureRepository>();
            await using var edit = await repo.BeginEditAsync(owner, createdSite.Id, null, CancellationToken.None);
            zoneId = edit.Structure.AddUnit(UnitType.ZONE, "Z_LIVE", maxCapacity: 5);
            edit.Structure.AddSlot(zoneId, "C01", VehicleType.CAR);
            await edit.CommitAsync(null, null, CancellationToken.None);
        }

        Assert.Equal(4L, await env.CountOutboxMessagesAsync());
        var editRow = await env.ReadLatestOutboxAsync();
        AssertValidLayoutBody(editRow.Body, env.TenantId, createdSite.Id,
            [LayoutInvalidationResources.Structure, LayoutInvalidationResources.FullLayout, LayoutInvalidationResources.CapacitySummary]);

        // 4. No-op edit (no mutation, before == after) commits with 0 new outbox rows.
        using (var scope = provider.CreateScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<IParkingStructureRepository>();
            await using var edit = await repo.BeginEditAsync(owner, createdSite.Id, null, CancellationToken.None);
            await edit.CommitAsync(null, null, CancellationToken.None);
        }

        Assert.Equal(4L, await env.CountOutboxMessagesAsync());
    }

    [StructurePostgresFact, Trait("Category", "Postgres")]
    public async Task MaintenanceWindowStore_EmitsLayoutAndMaintenanceOutbox_AndRollbackProducesZeroOutboxRows()
    {
        await using var env = await FacilitySlice3IsolatedDatabaseEnv.CreateAsync();
        await using var provider = env.BuildProvider(outboxDeliveryEnabled: false, rabbitMqConnection: null);
        var owner = new OwnerScope(env.ActorId, env.TenantId);
        var start = DateTime.UtcNow.AddHours(1);
        var end = DateTime.UtcNow.AddHours(3);

        MaintenanceWindow window;
        using (var scope = provider.CreateScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<IMaintenanceWindowStore>();
            window = await store.CreateAsync(owner, env.SiteId, start, end, "Planned resurfacing", CancellationToken.None);
        }

        Assert.Equal(2L, await env.CountOutboxMessagesAsync());

        // Overlapping window fails exclusion constraint and emits 0 new outbox rows.
        using (var scope = provider.CreateScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<IMaintenanceWindowStore>();
            var ex = await Assert.ThrowsAsync<StructureException>(() =>
                store.CreateAsync(owner, env.SiteId, start.AddMinutes(30), end.AddMinutes(30), "Overlap", CancellationToken.None));
            Assert.Equal("STRUCTURE_IN_USE", ex.Code);
        }
        Assert.Equal(2L, await env.CountOutboxMessagesAsync());

        // Extend emits both layout invalidation and revision=2 maintenance event.
        using (var scope = provider.CreateScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<IMaintenanceWindowStore>();
            _ = await store.ExtendAsync(owner, env.SiteId, window.Id, end.AddHours(1), CancellationToken.None);
        }
        Assert.Equal(4L, await env.CountOutboxMessagesAsync());

        // Cancel emits both layout invalidation and revision=3 CLEARED maintenance event.
        using (var scope = provider.CreateScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<IMaintenanceWindowStore>();
            await store.CancelAsync(owner, env.SiteId, window.Id, CancellationToken.None);
        }
        Assert.Equal(6L, await env.CountOutboxMessagesAsync());
    }

    [StructurePostgresFact, Trait("Category", "Postgres")]
    public async Task OccupancyProjectionRepository_AppliesProjectionWithoutEmittingDuplicateLayoutInvalidation()
    {
        await using var env = await FacilitySlice3IsolatedDatabaseEnv.CreateAsync();
        await using var provider = env.BuildProvider(outboxDeliveryEnabled: false, rabbitMqConnection: null);

        var occEventId = Guid.NewGuid();
        var sessionA = Guid.NewGuid();
        var relEventId = Guid.NewGuid();

        // 1. Fresh SlotStateChanged (AVAILABLE -> OCCUPIED) updates projection without duplicate Facility LayoutInvalidatedV1.
        using (var scope = provider.CreateScope())
        {
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            Assert.True(await mediator.Send(new ApplyOccupancyProjectionCommand(
                new OccupancyProjectionEvent(occEventId, "SlotStateChanged", DateTimeOffset.UtcNow, 1, env.SiteId, env.SlotId, sessionA, "OCCUPIED")),
                CancellationToken.None));
        }

        Assert.Equal(0L, await env.CountOutboxMessagesAsync());
        Assert.Equal("OCCUPIED", await env.ScalarStringAsync($"SELECT physical_state FROM parking_slots WHERE id = '{env.SlotId}'"));

        // 2. Duplicate eventId returns false and emits 0 outbox rows.
        using (var scope = provider.CreateScope())
        {
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            Assert.False(await mediator.Send(new ApplyOccupancyProjectionCommand(
                new OccupancyProjectionEvent(occEventId, "SlotStateChanged", DateTimeOffset.UtcNow, 2, env.SiteId, env.SlotId, sessionA, "AVAILABLE")),
                CancellationToken.None));
        }
        Assert.Equal(0L, await env.CountOutboxMessagesAsync());

        // 3. Same-state no-op (already OCCUPIED) advances watermark without emitting outbox row.
        using (var scope = provider.CreateScope())
        {
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            Assert.True(await mediator.Send(new ApplyOccupancyProjectionCommand(
                new OccupancyProjectionEvent(Guid.NewGuid(), "SlotStateChanged", DateTimeOffset.UtcNow, 2, env.SiteId, env.SlotId, sessionA, "OCCUPIED")),
                CancellationToken.None));
        }
        Assert.Equal(0L, await env.CountOutboxMessagesAsync());

        // 4. Stale lower sequence returns false and emits 0 outbox rows.
        using (var scope = provider.CreateScope())
        {
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            Assert.False(await mediator.Send(new ApplyOccupancyProjectionCommand(
                new OccupancyProjectionEvent(Guid.NewGuid(), "SlotStateChanged", DateTimeOffset.UtcNow, 1, env.SiteId, env.SlotId, sessionA, "AVAILABLE")),
                CancellationToken.None));
        }
        Assert.Equal(0L, await env.CountOutboxMessagesAsync());

        // 5. OccupancyReleased (OCCUPIED -> AVAILABLE) commits release ledger with 0 duplicate outbox rows.
        using (var scope = provider.CreateScope())
        {
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            Assert.True(await mediator.Send(new ApplyOccupancyProjectionCommand(
                new OccupancyProjectionEvent(relEventId, "OccupancyReleased", DateTimeOffset.UtcNow, 3, env.SiteId, env.SlotId, sessionA, null)),
                CancellationToken.None));
        }
        Assert.Equal(0L, await env.CountOutboxMessagesAsync());
        Assert.Equal("AVAILABLE", await env.ScalarStringAsync($"SELECT physical_state FROM parking_slots WHERE id = '{env.SlotId}'"));

        // 6. Re-occupy with session B (seq 4), then redeliver spent release for session A (seq 5 -> stays OCCUPIED).
        using (var scope = provider.CreateScope())
        {
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            Assert.True(await mediator.Send(new ApplyOccupancyProjectionCommand(
                new OccupancyProjectionEvent(Guid.NewGuid(), "SlotStateChanged", DateTimeOffset.UtcNow, 4, env.SiteId, env.SlotId, Guid.NewGuid(), "OCCUPIED")),
                CancellationToken.None));
            Assert.True(await mediator.Send(new ApplyOccupancyProjectionCommand(
                new OccupancyProjectionEvent(Guid.NewGuid(), "OccupancyReleased", DateTimeOffset.UtcNow, 5, env.SiteId, env.SlotId, sessionA, null)),
                CancellationToken.None));
        }
        Assert.Equal(0L, await env.CountOutboxMessagesAsync());
        Assert.Equal("OCCUPIED", await env.ScalarStringAsync($"SELECT physical_state FROM parking_slots WHERE id = '{env.SlotId}'"));

        // 7. Release with null SlotId records processed_events with 0 outbox rows.
        using (var scope = provider.CreateScope())
        {
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            Assert.False(await mediator.Send(new ApplyOccupancyProjectionCommand(
                new OccupancyProjectionEvent(Guid.NewGuid(), "OccupancyReleased", DateTimeOffset.UtcNow, 6, env.SiteId, null, Guid.NewGuid(), null)),
                CancellationToken.None));
        }
        Assert.Equal(0L, await env.CountOutboxMessagesAsync());
    }

    [StructureRabbitMqFact, Trait("Category", "RabbitMQ")]
    public async Task OccupancyProjectionWorker_CommitsProjectionWithoutDuplicateLayoutInvalidation()
    {
        await using var env = await FacilitySlice3IsolatedDatabaseEnv.CreateAsync();
        var rabbitConn = Environment.GetEnvironmentVariable("SMARTPARK_RABBITMQ_TEST_CONNECTION")!;
        var suffix = Guid.NewGuid().ToString("N");
        var projExchange = $"smartpark-occupancy-test-{suffix}";
        var projQueue = $"smartpark-facility-occupancy-test-{suffix}";
        var relayQueue = $"smartpark-operation-layout-invalidated-v1-test-{suffix}";

        var broadcasts = new List<OpsOutboxMessage>();
        await using var opsProvider = BuildOperationsRelayProvider(rabbitConn, relayQueue, broadcasts);
        await StartHostedServicesAsync(opsProvider);
        await WaitForBusHealthyAsync(opsProvider);

        await using var facilityProvider = env.BuildProvider(outboxDeliveryEnabled: true, rabbitMqConnection: rabbitConn);
        var worker = new OccupancyProjectionWorker(
            facilityProvider.GetRequiredService<IServiceScopeFactory>(),
            Microsoft.Extensions.Options.Options.Create(new RabbitMqProjectionOptions
            {
                ConnectionString = rabbitConn,
                Exchange = projExchange,
                Queue = projQueue,
                PrefetchCount = 4
            }),
            NullLogger<OccupancyProjectionWorker>.Instance);

        try
        {
            await StartHostedServicesAsync(facilityProvider);
            await WaitForBusHealthyAsync(facilityProvider);
            await worker.StartAsync(CancellationToken.None);

            var eventId = Guid.NewGuid();
            var payloadJson = JsonSerializer.Serialize(new
            {
                eventId,
                eventType = "SlotStateChanged",
                occurredAt = DateTimeOffset.UtcNow,
                sequenceNumber = 1L,
                siteId = env.SiteId,
                payload = new { slotId = env.SlotId, sessionId = Guid.NewGuid(), physicalState = "OCCUPIED" }
            });

            var factory = new ConnectionFactory { Uri = new Uri(rabbitConn) };
            await using var conn = await factory.CreateConnectionAsync();
            await WaitUntilAsync(async () =>
                {
                    try
                    {
                        await using var probe = await conn.CreateChannelAsync();
                        var ok = await probe.QueueDeclarePassiveAsync(projQueue);
                        return ok.ConsumerCount >= 1;
                    }
                    catch
                    {
                        return false;
                    }
                },
                TimeSpan.FromSeconds(10),
                "Expected OccupancyProjectionWorker to bind queue and start consuming.");
            await using var channel = await conn.CreateChannelAsync();

            await channel.BasicPublishAsync(projExchange, "occupancy.changed", Encoding.UTF8.GetBytes(payloadJson));

            await WaitUntilAsync(
                async () => await env.ScalarStringAsync($"SELECT physical_state FROM parking_slots WHERE id = '{env.SlotId}'") == "OCCUPIED",
                TimeSpan.FromSeconds(15),
                "Expected OccupancyProjectionWorker to commit projection.");

            Assert.Empty(broadcasts);
            Assert.Equal(0L, await env.CountOutboxMessagesAsync());
        }
        finally
        {
            await worker.StopAsync(CancellationToken.None);
            await StopHostedServicesAsync(facilityProvider);
            await StopHostedServicesAsync(opsProvider);
            await DeleteTestTopologyAsync(rabbitConn, relayQueue, null);
            await DeleteTestTopologyAsync(rabbitConn, projQueue, projExchange);
        }
    }

    private static async Task WaitUntilAsync(Func<Task<bool>> condition, TimeSpan timeout, string message)
    {
        var deadline = DateTimeOffset.UtcNow + timeout;
        while (DateTimeOffset.UtcNow < deadline)
        {
            if (await condition()) return;
            await Task.Delay(150);
        }
        Assert.Fail(message);
    }

    private static Guid AssertValidLayoutBody(string jsonBody, Guid expectedTenantId, Guid expectedSiteId, string[] expectedResources)
    {
        using var doc = JsonDocument.Parse(jsonBody);
        var msg = doc.RootElement.GetProperty("message");
        var eventId = msg.GetProperty("eventId").GetGuid();
        Assert.NotEqual(Guid.Empty, eventId);
        Assert.Equal(LayoutInvalidationResources.CurrentSchemaVersion, msg.GetProperty("schemaVersion").GetInt32());
        Assert.Equal(expectedTenantId, msg.GetProperty("tenantId").GetGuid());
        Assert.Equal(expectedSiteId, msg.GetProperty("siteId").GetGuid());
        var actual = msg.GetProperty("affectedResources").EnumerateArray().Select(x => x.GetString()!).ToArray();
        Assert.Equal(expectedResources, actual);
        return eventId;
    }

    private static ServiceProvider BuildOperationsRelayProvider(
        string rabbitMqConnection,
        string queueName,
        List<OpsOutboxMessage> broadcasts)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IRealtimeLayoutBroadcaster>(new ThreadSafeRecordingBroadcaster(broadcasts));
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ReservationAdmission:Enabled"] = "false",
                ["Messaging:AuditEnabled"] = "false",
                ["Messaging:Enabled"] = "false",
                ["Messaging:LayoutRelayEnabled"] = "true",
                ["Messaging:LayoutRelayQueueName"] = queueName,
                ["RabbitMq:ConnectionString"] = rabbitMqConnection
            })
            .Build();
        services.AddReservationMessaging(config);
        return services.BuildServiceProvider();
    }

    private static async Task StartHostedServicesAsync(IServiceProvider provider)
    {
        foreach (var svc in provider.GetServices<IHostedService>())
            await svc.StartAsync(CancellationToken.None);
    }

    private static async Task StopHostedServicesAsync(IServiceProvider provider)
    {
        foreach (var svc in provider.GetServices<IHostedService>().Reverse())
        {
            try { await svc.StopAsync(CancellationToken.None); }
            catch { /* teardown cleanup */ }
        }
    }

    private static async Task WaitForBusHealthyAsync(IServiceProvider provider)
    {
        var bus = provider.GetRequiredService<IBusControl>();
        await WaitUntilAsync(
            () => Task.FromResult(bus.CheckHealth().Status == BusHealthStatus.Healthy),
            TimeSpan.FromSeconds(15),
            "Expected MassTransit bus to become healthy.");
    }

    private static async Task DeleteTestTopologyAsync(string rabbitMqConnection, string queueName, string? exchangeName)
    {
        try
        {
            var factory = new ConnectionFactory { Uri = new Uri(rabbitMqConnection) };
            await using var conn = await factory.CreateConnectionAsync();
            await using var channel = await conn.CreateChannelAsync();
            await channel.QueueDeleteAsync(queueName, ifUnused: false, ifEmpty: false);
            await channel.ExchangeDeleteAsync(queueName, ifUnused: false);
            if (!string.IsNullOrWhiteSpace(exchangeName))
                await channel.ExchangeDeleteAsync(exchangeName, ifUnused: false);
        }
        catch
        {
            // Best-effort RabbitMQ test topology cleanup.
        }
    }

    [StructurePostgresFact, Trait("Category", "Postgres")]
    public async Task EmergencyRestrictionStore_AndStructureMembershipUpdate_StageRequiredOutbox_WithoutOverwritingPhysicalState()
    {
        await using var env = await FacilitySlice3IsolatedDatabaseEnv.CreateAsync();
        await using var provider = env.BuildProvider(outboxDeliveryEnabled: false, rabbitMqConnection: null);
        var owner = new OwnerScope(env.ActorId, env.TenantId);

        // Mark A01 as administrative UNAVAILABLE beforehand to prove FORCED_MAINTENANCE never clobbers it.
        await using (var conn = await env.DataSource.OpenConnectionAsync())
        {
            await new NpgsqlCommand($"UPDATE parking_slots SET physical_state = 'UNAVAILABLE' WHERE id = '{env.SlotId}'", conn)
                .ExecuteNonQueryAsync();
        }

        // 1. EmergencyRestrictionStore.CreateAsync writes restriction + OutboxMessage rows atomically, with 0 physical_state overwrite.
        EmergencyRestriction restriction;
        using (var scope = provider.CreateScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<IEmergencyRestrictionStore>();
            restriction = await store.CreateAsync(
                env.TenantId,
                env.SiteId,
                env.ActorId,
                "OWNER",
                EmergencyRestrictionRules.ForcedMaintenanceMode,
                EmergencyRestrictionRules.UnitScope,
                env.UnitId,
                slotId: null,
                "Structural cable inspection",
                effectiveUntil: null,
                CancellationToken.None);
        }

        Assert.Equal(2L, await env.CountOutboxMessagesAsync());
        Assert.Equal("UNAVAILABLE", await env.ScalarStringAsync($"SELECT physical_state FROM parking_slots WHERE id = '{env.SlotId}'"));

        // 2. Adding a new slot inside the restricted unit updates affected_slot_ids & emits FacilityStructureChangedV1 + FacilityCapacityRestrictedV1 without overwriting physical_state.
        Guid addedSlotId;
        using (var scope = provider.CreateScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<IParkingStructureRepository>();
            await using var edit = await repo.BeginEditAsync(owner, env.SiteId, null, CancellationToken.None);
            addedSlotId = edit.Structure.AddSlot(env.UnitId, "A02", VehicleType.CAR);
            await edit.CommitAsync(null, null, CancellationToken.None);
        }

        Assert.Equal(5L, await env.CountOutboxMessagesAsync());
        var affectedJson = await env.ScalarStringAsync(
            $"SELECT affected_slot_ids::text FROM structure_emergency_restrictions WHERE id = '{restriction.Id}'");
        Assert.NotNull(affectedJson);
        Assert.Contains(env.SlotId.ToString(), affectedJson!, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(addedSlotId.ToString(), affectedJson!, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("UNAVAILABLE", await env.ScalarStringAsync($"SELECT physical_state FROM parking_slots WHERE id = '{env.SlotId}'"));
        Assert.Equal("AVAILABLE", await env.ScalarStringAsync($"SELECT physical_state FROM parking_slots WHERE id = '{addedSlotId}'"));

        // 3. EmergencyRestrictionStore.ReleaseAsync emits FacilityCapacityRestrictionReleasedV1 + LayoutInvalidatedV1, preserving physical_state.
        using (var scope = provider.CreateScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<IEmergencyRestrictionStore>();
            var released = await store.ReleaseAsync(
                env.TenantId, env.SiteId, restriction.Id, env.ActorId, "OWNER", CancellationToken.None);
            Assert.NotNull(released);
        }

        Assert.Equal(7L, await env.CountOutboxMessagesAsync());
        Assert.Equal("UNAVAILABLE", await env.ScalarStringAsync($"SELECT physical_state FROM parking_slots WHERE id = '{env.SlotId}'"));
        Assert.Equal("AVAILABLE", await env.ScalarStringAsync($"SELECT physical_state FROM parking_slots WHERE id = '{addedSlotId}'"));

        var types = await env.ReadOutboxMessageTypesAsync();
        Assert.Contains(types, t => t.Contains(nameof(FacilityCapacityRestrictedV1), StringComparison.Ordinal));
        Assert.Contains(types, t => t.Contains(nameof(FacilityStructureChangedV1), StringComparison.Ordinal));
        Assert.Contains(types, t => t.Contains(nameof(FacilityCapacityRestrictionReleasedV1), StringComparison.Ordinal));
        Assert.Contains(types, t => t.Contains(nameof(LayoutInvalidatedV1), StringComparison.Ordinal));
    }

    [StructureRabbitMqFact, Trait("Category", "Postgres"), Trait("Category", "RabbitMQ")]
    public async Task RequiredAuthoritativeFacts_DrainToBoundRabbitMqExchanges_WhenLayoutOutboxIsDisabled()
    {
        await using var env = await FacilitySlice3IsolatedDatabaseEnv.CreateAsync();
        var rabbitConn = Environment.GetEnvironmentVariable("SMARTPARK_RABBITMQ_TEST_CONNECTION")!;
        var suffix = Guid.NewGuid().ToString("N");
        var owner = new OwnerScope(env.ActorId, env.TenantId);

        var bindings = new (string Key, string Exchange, string Queue)[]
        {
            ("structure", FacilityStructureTopology.ChangedExchangeName, $"smartpark-phaseb-test-{suffix}-structure"),
            ("maintenance", FacilityMaintenanceTopology.ChangedExchangeName, $"smartpark-phaseb-test-{suffix}-maintenance"),
            ("restricted", FacilityCapacityRestrictionTopology.RestrictedExchangeName, $"smartpark-phaseb-test-{suffix}-restricted"),
            ("released", FacilityCapacityRestrictionTopology.ReleasedExchangeName, $"smartpark-phaseb-test-{suffix}-released"),
            ("layout", LayoutInvalidationResources.ExchangeName, $"smartpark-phaseb-test-{suffix}-layout")
        };

        var factory = new ConnectionFactory { Uri = new Uri(rabbitConn) };
        await using var rmqConn = await factory.CreateConnectionAsync();
        await using var channel = await rmqConn.CreateChannelAsync();
        foreach (var (_, exchange, queue) in bindings)
        {
            await channel.ExchangeDeclareAsync(exchange, ExchangeType.Fanout, durable: true, autoDelete: false);
            await channel.QueueDeclareAsync(queue, durable: true, exclusive: false, autoDelete: false);
            await channel.QueueBindAsync(queue, exchange, string.Empty);
        }

        await using var facilityProvider = env.BuildProvider(
            outboxDeliveryEnabled: true,
            rabbitMqConnection: rabbitConn,
            layoutOutboxEnabled: false);

        try
        {
            await StartHostedServicesAsync(facilityProvider);
            await WaitForBusHealthyAsync(facilityProvider);

            using (var scope = facilityProvider.CreateScope())
            {
                var repo = scope.ServiceProvider.GetRequiredService<IParkingStructureRepository>();
                await using var edit = await repo.BeginEditAsync(owner, env.SiteId, null, CancellationToken.None);
                edit.Structure.AddSlot(env.UnitId, "B01", VehicleType.CAR);
                await edit.CommitAsync(null, null, CancellationToken.None);
            }

            using (var scope = facilityProvider.CreateScope())
            {
                var mwStore = scope.ServiceProvider.GetRequiredService<IMaintenanceWindowStore>();
                var start = DateTime.UtcNow.AddHours(1);
                await mwStore.CreateAsync(owner, env.SiteId, start, start.AddHours(2), "Nightly calibration", CancellationToken.None);
            }

            using (var scope = facilityProvider.CreateScope())
            {
                var erStore = scope.ServiceProvider.GetRequiredService<IEmergencyRestrictionStore>();
                var created = await erStore.CreateAsync(
                    env.TenantId, env.SiteId, env.ActorId, "OWNER",
                    EmergencyRestrictionRules.EmergencyMode, EmergencyRestrictionRules.SiteScope,
                    null, null, "Gate barrier fault", null, CancellationToken.None);
                await erStore.ReleaseAsync(env.TenantId, env.SiteId, created.Id, env.ActorId, "OWNER", CancellationToken.None);
            }

            var requiredQueues = bindings.Where(b => b.Key != "layout").ToArray();
            var bodies = new Dictionary<string, string>(StringComparer.Ordinal);
            await WaitUntilAsync(async () =>
            {
                if (await env.CountOutboxMessagesAsync() != 0)
                    return false;

                foreach (var (key, _, queue) in requiredQueues)
                {
                    if (bodies.ContainsKey(key)) continue;
                    var msg = await channel.BasicGetAsync(queue, autoAck: true);
                    if (msg is not null)
                        bodies[key] = Encoding.UTF8.GetString(msg.Body.ToArray());
                }

                return bodies.Count == requiredQueues.Length;
            }, TimeSpan.FromSeconds(15), "Expected all 4 authoritative Facility fact types to drain to RabbitMQ with LayoutOutboxEnabled=false.");

            foreach (var (key, _, _) in requiredQueues)
                Assert.Contains(env.SiteId.ToString(), bodies[key], StringComparison.OrdinalIgnoreCase);

            var layoutMsg = await channel.BasicGetAsync(bindings.Single(b => b.Key == "layout").Queue, autoAck: true);
            Assert.Null(layoutMsg);
        }
        finally
        {
            await StopHostedServicesAsync(facilityProvider);
            foreach (var (_, _, queue) in bindings)
            {
                try { await channel.QueueDeleteAsync(queue, ifUnused: false, ifEmpty: false); }
                catch { /* best-effort test queue cleanup */ }
            }
        }
    }
}
