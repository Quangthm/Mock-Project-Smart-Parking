using MassTransit;
using MassTransit.Testing;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmartParking.NotificationAuditService.Application;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Persistence;
using SmartParking.NotificationAuditService.Application.Contracts.Audit;
using SmartParking.NotificationAuditService.Application.Usecase.AuditProjections;
using SmartParking.NotificationAuditService.Infrastructure.Consumers;
using SmartParking.NotificationAuditService.Persistence.Context;
using SmartParking.NotificationAuditService.Persistence.Repositories;

namespace SmartParking.NotificationAuditService.Tests.Infrastructure;

public class UserOriginatedAuditProjectionConsumerTests
{
    [Fact]
    public async Task UserServiceEventsProjectOnceAndHandleRedeliveryIdempotently()
    {
        var services = new ServiceCollection();
        var dbName = Guid.NewGuid().ToString();
        services.AddDbContext<NotificationAuditDbContext>(options =>
            options.UseInMemoryDatabase(dbName));
        services.AddLogging();
        services.AddApplicationServices();
        services.AddScoped<ICentralAuditProjectionRepository, CentralAuditProjectionRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddMassTransitTestHarness(cfg => cfg.AddConsumer<AuditProjectionConsumer>());

        var provider = services.BuildServiceProvider();
        var harness = provider.GetRequiredService<ITestHarness>();
        harness.TestTimeout = TimeSpan.FromSeconds(30);
        harness.TestInactivityTimeout = TimeSpan.FromSeconds(10);
        await harness.Start();
        try
        {
            var lockUserId = Guid.NewGuid();
            var lockEvent = new AuditProjectionEvent
            {
                EventId = Guid.NewGuid(),
                OriginatingService = "UserService",
                ActorId = Guid.NewGuid(),
                ActorRole = "ADMIN",
                Action = "LOCK_USER",
                ResourceType = "User",
                ResourceId = lockUserId,
                Details =
                    "{\"scope\":\"USER\",\"targetUserId\":\"" + lockUserId +
                    "\",\"targetAccountId\":null,\"reason\":\"policy\",\"revokedSessionCount\":2}",
                OccurredAt = DateTimeOffset.UtcNow,
                CorrelationId = "trace-123"
            };
            var disableAccountEvent = new AuditProjectionEvent
            {
                EventId = Guid.NewGuid(),
                OriginatingService = "UserService",
                ActorId = Guid.NewGuid(),
                ActorRole = "ADMIN",
                Action = "DISABLE_ACCOUNT",
                ResourceType = "Account",
                ResourceId = Guid.NewGuid(),
                Details = "{\"scope\":\"ACCOUNT\",\"targetAccountId\":\"" + Guid.NewGuid() + "\"}",
                OccurredAt = DateTimeOffset.UtcNow,
                CorrelationId = "trace-456"
            };

            await harness.Bus.Publish(lockEvent);
            var consumerHarness = harness.GetConsumerHarness<AuditProjectionConsumer>();
            Assert.True(await consumerHarness.Consumed.Any<AuditProjectionEvent>());

            await harness.Bus.Publish(lockEvent);
            await harness.Bus.Publish(disableAccountEvent);
            await Task.Delay(500);

            using var scope = provider.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<NotificationAuditDbContext>();
            var rows = await db.CentralAuditProjections
                .Where(projection => projection.EventId == lockEvent.EventId ||
                    projection.EventId == disableAccountEvent.EventId)
                .ToListAsync();

            Assert.Equal(2, rows.Count);
            var locked = Assert.Single(rows, row => row.EventId == lockEvent.EventId);
            Assert.Equal("UserService", locked.OriginatingService);
            Assert.Equal("LOCK_USER", locked.Action);
            Assert.Equal("User", locked.ResourceType);
            var disabled = Assert.Single(rows, row => row.EventId == disableAccountEvent.EventId);
            Assert.Equal("DISABLE_ACCOUNT", disabled.Action);
            Assert.Equal("Account", disabled.ResourceType);
            Assert.All(rows, row =>
            {
                Assert.DoesNotContain("password", row.Details, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("token", row.Details, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("secret", row.Details, StringComparison.OrdinalIgnoreCase);
            });
        }
        finally
        {
            await harness.Stop();
        }
    }

    [Fact]
    public async Task RedeliveredEventIdIsReportedAsADuplicateByTheHandler()
    {
        var services = new ServiceCollection();
        var dbName = Guid.NewGuid().ToString();
        services.AddDbContext<NotificationAuditDbContext>(options =>
            options.UseInMemoryDatabase(dbName));
        services.AddLogging();
        services.AddApplicationServices();
        services.AddScoped<ICentralAuditProjectionRepository, CentralAuditProjectionRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        await using var provider = services.BuildServiceProvider();
        var mediator = provider.GetRequiredService<IMediator>();
        var command = new RecordAuditProjectionCommand
        {
            EventId = Guid.NewGuid(),
            OriginatingService = "UserService",
            ActorId = Guid.NewGuid(),
            ActorRole = "ADMIN",
            Action = "DISABLE_USER",
            ResourceType = "User",
            ResourceId = Guid.NewGuid(),
            Details = "{\"scope\":\"USER\"}",
            OccurredAt = DateTimeOffset.UtcNow
        };

        var first = await mediator.Send(command);
        var second = await mediator.Send(command);

        Assert.True(first.IsSuccess);
        Assert.False(first.IsDuplicate);
        Assert.True(second.IsSuccess);
        Assert.True(second.IsDuplicate);

        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationAuditDbContext>();
        Assert.Equal(1, await db.CentralAuditProjections.CountAsync());
    }
}