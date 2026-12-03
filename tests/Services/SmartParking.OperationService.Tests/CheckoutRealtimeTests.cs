using System.Reflection;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.Common.Interfaces.Services;
using SmartParking.OperationService.Application.Reservations;
using SmartParking.OperationService.Application.Usecase.ReservationGate;
using SmartParking.OperationService.Domain.Entities;
using SmartParking.OperationService.Infrastructure.Messaging;
using SmartParking.OperationService.Infrastructure.Outbox;
using SmartParking.OperationService.Infrastructure.Reservations;
using SmartParking.OperationService.Persistence;
using SmartParking.OperationService.Persistence.Repositories;
using SmartParking.OperationService.Tests.TestDoubles;

namespace SmartParking.OperationService.Tests;

public class CheckoutRealtimeTests
{
    [Theory]
    [InlineData("SnapshotRequired")]
    [InlineData("OccupancyReleased")]
    public async Task Outbox_BroadcastsCommittedRefreshWithoutFacilityProjection(string eventType)
    {
        var message = new OutboxMessage(Guid.NewGuid(), eventType, DateTimeOffset.UtcNow, 0, Guid.NewGuid(), "{}");
        var claimed = false;
        var broadcasts = new List<OutboxMessage>();
        var completed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var store = Stub<IOccupancyOutboxStore>(name => {
            if (name == "MarkPublishedAsync") { completed.TrySetResult(); return Task.CompletedTask; }
            Assert.Equal("ClaimBatchAsync", name);
            IReadOnlyList<OutboxMessage> batch = claimed ? [] : [message];
            claimed = true;
            return Task.FromResult(batch);
        });
        using var provider = new ServiceCollection()
            .AddSingleton(store)
            .AddSingleton(Stub<IRealtimeLayoutBroadcaster>(_ => { broadcasts.Add(message); return Task.CompletedTask; }))
            .BuildServiceProvider();
        using var worker = new OccupancyOutboxWorker(
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<OccupancyOutboxWorker>.Instance);
        await worker.StartAsync(CancellationToken.None);
        try { await completed.Task.WaitAsync(TimeSpan.FromSeconds(5)); }
        finally { await worker.StopAsync(CancellationToken.None); }
        Assert.Same(message, Assert.Single(broadcasts));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PaidDeparture_StagesRefreshInSameUnitOfWorkOnlyForMatchingOrder(bool matches)
    {
        var orderId = Guid.NewGuid();
        var session = new ParkingSessionRow { Id = Guid.NewGuid(), TenantId = Guid.NewGuid(), SiteId = Guid.NewGuid(),
            NormalizedPlate = "51A12345", EntryTime = DateTimeOffset.UtcNow.AddHours(-1), SessionStatus = "ACTIVE" };
        session.AwaitCheckoutPayment(orderId);
        var calls = new List<string>();
        using var db = new ReservationDbContext(new DbContextOptionsBuilder<ReservationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var store = new OccupancyOutboxStore(db);
        var transaction = Stub<IUnitOfWorkTransaction>(name => {
            if (name == "CommitAsync") { calls.Add("commit"); return Task.CompletedTask; }
            return ValueTask.CompletedTask;
        });
        var work = Stub<IUnitOfWork>(name => {
            if (name == "BeginTransactionAsync") return Task.FromResult(transaction);
            Assert.Equal("SaveChangesAsync", name);
            Assert.Single(db.OutboxEvents.Local);
            Assert.Equal("COMPLETED", session.SessionStatus);
            calls.Add("save");
            return db.SaveChangesAsync();
        });
        var sessions = Stub<IParkingSessionRepository>(_ => Task.FromResult<ParkingSessionRow?>(session));
        var guards = Stub<IOperationsConcurrency>(_ => Task.CompletedTask);
        var allocations = Stub<ISlotAllocationRepository>(_ => Task.FromResult<IReadOnlyList<SlotAllocationRow>>([]));
        var handler = new SimulatePaidGateDepartureCommandHandler(sessions, Stub<IReservationRepository>(_ => throw new Exception()),
            allocations, guards, work, store);

        var settled = new SimulatePaidGateDepartureCommand(session.TenantId, session.SiteId, "PARKING_SESSION",
            session.Id, matches ? orderId : Guid.NewGuid(), DateTimeOffset.UtcNow);
        await handler.Handle(settled, CancellationToken.None);
        await handler.Handle(settled, CancellationToken.None);

        if (!matches) { Assert.Empty(calls); Assert.Empty(db.OutboxEvents.Local); return; }
        Assert.Equal(new[] { "save", "commit" }, calls);
        var message = Assert.Single(await db.OutboxEvents.ToListAsync());
        Assert.Equal("SnapshotRequired", message.EventType);
        Assert.Equal(session.SiteId, message.SiteId);
        Assert.Contains("bookings", message.Payload, StringComparison.Ordinal);
        Assert.Contains("full-layout", message.Payload, StringComparison.Ordinal);
        Assert.Contains("capacity-summary", message.Payload, StringComparison.Ordinal);
        Assert.Null(message.PublishedAt);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReservationMessaging_RegistersRequiredConsumersAndOptionalLayoutRelay(bool layoutRelay)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Reservation"] = "Host=127.0.0.1;Port=1;Database=unused",
                ["ReservationAdmission:BrokerUser"] = "smartpark_test",
                ["ReservationAdmission:BrokerPassword"] = "not-a-real-secret",
                ["Messaging:LayoutRelayEnabled"] = layoutRelay ? "true" : "false"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddReservationMessaging(config);

        Assert.Contains(services, service => service.ServiceType == typeof(IBusControl));
        Assert.Contains(services, service => service.ServiceType == typeof(IAdmissionMessages));
        Assert.Contains(services, service => service.ServiceType == typeof(ICancellationSagaStarter));
        Assert.Contains(services, service => service.ServiceType == typeof(PaymentSucceededConsumer));
        Assert.Contains(services, service => service.ServiceType == typeof(AppealRefundStatusSyncedConsumer));
        Assert.Contains(services, service => service.ServiceType == typeof(ReservationZeroReceiptIssuedConsumer));
        Assert.Equal(layoutRelay, services.Any(service => service.ServiceType == typeof(LayoutInvalidatedConsumer)));
    }

    [Fact]
    public async Task LayoutInvalidatedConsumer_RelaysValidFacilityInvalidation_AndIgnoresUnknownSchemaOrResources()
    {
        var broadcasts = new List<OutboxMessage>();
        var capturingBroadcaster = new RecordingLayoutBroadcaster(broadcasts);
        var consumer = new LayoutInvalidatedConsumer(capturingBroadcaster);

        var siteId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var eventId = Guid.NewGuid();
        var occurredAt = DateTimeOffset.UtcNow;

        await consumer.Consume(CreateConsumeContext(new FacilityLayoutInvalidatedMessage(
            eventId,
            FacilityLayoutInvalidationTopology.CurrentSchemaVersion,
            occurredAt,
            tenantId,
            siteId,
            [FacilityLayoutInvalidationTopology.FullLayout, "bookings", FacilityLayoutInvalidationTopology.CapacitySummary])));

        var relayed = Assert.Single(broadcasts);
        Assert.Equal(eventId, relayed.EventId);
        Assert.Equal("SnapshotRequired", relayed.EventType);
        Assert.Equal(siteId, relayed.SiteId);
        Assert.Contains("full-layout", relayed.Payload, StringComparison.Ordinal);
        Assert.Contains("capacity-summary", relayed.Payload, StringComparison.Ordinal);
        Assert.DoesNotContain("bookings", relayed.Payload, StringComparison.Ordinal);

        broadcasts.Clear();

        // Unknown schema version, empty IDs, or non-whitelisted resources only must be ignored safely.
        await consumer.Consume(CreateConsumeContext(new FacilityLayoutInvalidatedMessage(
            Guid.NewGuid(), 99, occurredAt, tenantId, siteId, [FacilityLayoutInvalidationTopology.FullLayout])));
        await consumer.Consume(CreateConsumeContext(new FacilityLayoutInvalidatedMessage(
            Guid.NewGuid(), 1, occurredAt, Guid.Empty, siteId, [FacilityLayoutInvalidationTopology.FullLayout])));
        await consumer.Consume(CreateConsumeContext(new FacilityLayoutInvalidatedMessage(
            Guid.NewGuid(), 1, occurredAt, tenantId, Guid.Empty, [FacilityLayoutInvalidationTopology.FullLayout])));
        await consumer.Consume(CreateConsumeContext(new FacilityLayoutInvalidatedMessage(
            Guid.NewGuid(), 1, occurredAt, tenantId, siteId, ["bookings", "unknown"])));

        Assert.Empty(broadcasts);
    }

    private static ConsumeContext<FacilityLayoutInvalidatedMessage> CreateConsumeContext(FacilityLayoutInvalidatedMessage message) =>
        Stub<ConsumeContext<FacilityLayoutInvalidatedMessage>>(name => name switch
        {
            "get_Message" => message,
            "get_CancellationToken" => CancellationToken.None,
            _ => null
        });

    private static T Stub<T>(Func<string, object?> call) where T : class
    {
        var proxy = DispatchProxy.Create<T, PortStub>();
        ((PortStub)(object)proxy).Call = call;
        return proxy;
    }
    public class PortStub : DispatchProxy
    {
        public Func<string, object?> Call { get; set; } = null!;
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => Call(targetMethod!.Name);
    }
}
