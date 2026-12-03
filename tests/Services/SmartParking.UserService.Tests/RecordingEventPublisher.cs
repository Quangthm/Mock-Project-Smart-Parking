using UserService.Application.Common.Interfaces.MessageBroker;

namespace SmartParking.UserService.Tests;

internal class RecordingEventPublisher : IEventPublisher
{
    public List<object> Messages { get; } = [];

    public virtual Task PublishAsync<TMessage>(TMessage message, CancellationToken cancellationToken)
        where TMessage : class, IIntegrationEventMessage
    {
        Messages.Add(message);
        return Task.CompletedTask;
    }

    public async Task PublishManyAsync<TMessage>(IEnumerable<TMessage> messages,
        CancellationToken cancellationToken)
        where TMessage : class, IIntegrationEventMessage
    {
        foreach (var message in messages) await PublishAsync(message, cancellationToken);
    }
}