using MassTransit;
using MassTransit.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SmartParking.NotificationAuditService.Application.Contracts.Audit;
using UserService.Infrastructure.Messaging;

namespace SmartParking.UserService.Tests;

public sealed class MassTransitEventPublisherTests
{
    [Fact]
    public async Task AuditProjectionUsesTheStableEventIdAsTheMessageIdAndCarriesTheCorrelationHeader()
    {
        await using var provider = new ServiceCollection().AddLogging(builder => builder.ClearProviders())
            .AddMassTransitTestHarness().BuildServiceProvider();
        var harness = provider.GetRequiredService<ITestHarness>();
        await harness.Start();
        try
        {
            var audit = new AuditProjectionEvent
            {
                EventId = Guid.NewGuid(),
                OriginatingService = "UserService",
                ActorId = Guid.NewGuid(),
                ActorRole = "ADMIN",
                Action = "LOCK_USER",
                ResourceType = "User",
                ResourceId = Guid.NewGuid(),
                Details = "{\"scope\":\"USER\"}",
                OccurredAt = DateTimeOffset.UtcNow,
                CorrelationId = "trace-123"
            };

            await new MassTransitEventPublisher(harness.Bus).PublishAsync(audit, default);

            var published = Assert.Single(harness.Published.Select<AuditProjectionEvent>().ToList());
            Assert.Equal(audit.EventId, published.Context.MessageId);
            Assert.Equal("trace-123", published.Context.Headers.Get<string>("correlation-id"));
        }
        finally
        {
            await harness.Stop();
        }
    }

    [Fact]
    public async Task AuditProjectionWithoutCorrelationLeavesTheHeaderUnset()
    {
        await using var provider = new ServiceCollection().AddLogging(builder => builder.ClearProviders())
            .AddMassTransitTestHarness().BuildServiceProvider();
        var harness = provider.GetRequiredService<ITestHarness>();
        await harness.Start();
        try
        {
            var audit = new AuditProjectionEvent
            {
                EventId = Guid.NewGuid(),
                OriginatingService = "UserService",
                ActorId = Guid.NewGuid(),
                ActorRole = "ADMIN",
                Action = "DISABLE_ACCOUNT",
                ResourceType = "Account",
                ResourceId = Guid.NewGuid(),
                Details = "{}",
                OccurredAt = DateTimeOffset.UtcNow,
                CorrelationId = null
            };

            await new MassTransitEventPublisher(harness.Bus).PublishAsync(audit, default);

            var published = Assert.Single(harness.Published.Select<AuditProjectionEvent>().ToList());
            Assert.Equal(audit.EventId, published.Context.MessageId);
            Assert.Null(published.Context.Headers.Get<string>("correlation-id"));
        }
        finally
        {
            await harness.Stop();
        }
    }
}