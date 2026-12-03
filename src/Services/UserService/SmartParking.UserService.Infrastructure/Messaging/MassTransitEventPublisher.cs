using MassTransit;
using UserService.Application.Profiles.Events;
using UserService.Application.Common.Interfaces.MessageBroker;
using UserService.Application.Common.Interfaces.Services;
using SmartParking.NotificationAuditService.Application.Contracts.Audit;

namespace UserService.Infrastructure.Messaging;

/// <summary>
/// Resolves the scoped publish endpoint, which the EF Bus Outbox replaces with durable capture.
/// Never inject IBus here: doing so would bypass the request's AppDbContext and transaction.
/// </summary>
public sealed class MassTransitEventPublisher(IPublishEndpoint publishEndpoint) : IEventPublisher
{
    public Task PublishAsync<TMessage>(TMessage message, CancellationToken cancellationToken)
        where TMessage : class, IIntegrationEventMessage =>
        publishEndpoint.Publish(message, context =>
        {
            if (message is UserProfileNameChanged profile)
            {
                context.MessageId = profile.EventId;
                context.Headers.Set("correlation-id", profile.CorrelationId);
            }
            else if (message is OperatorAccessChanged access)
            {
                context.MessageId = access.EventId;
                context.CorrelationId = access.OperationId;
            }
            else if (message is AuditProjectionEvent audit)
            {
                context.MessageId = audit.EventId;
                if (!string.IsNullOrWhiteSpace(audit.CorrelationId))
                    context.Headers.Set("correlation-id", audit.CorrelationId);
            }
        }, cancellationToken);

    public async Task PublishManyAsync<TMessage>(IEnumerable<TMessage> messages, CancellationToken cancellationToken)
        where TMessage : class, IIntegrationEventMessage
    {
        // The scoped DbContext is not thread-safe.
        foreach (var message in messages)
            await PublishAsync(message, cancellationToken);
    }
}
