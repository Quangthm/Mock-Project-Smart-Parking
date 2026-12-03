using UserService.Application.Common.Interfaces.MessageBroker;

namespace SmartParking.UserService.Tests;

internal sealed class RecordingProfilePublisher : IEventPublisher
{
    public List<IIntegrationEventMessage> Events { get; } = [];
    public Task PublishAsync<T>(T message, CancellationToken cancellationToken) where T : class, IIntegrationEventMessage
    {
        cancellationToken.ThrowIfCancellationRequested(); Events.Add(message); return Task.CompletedTask;
    }
    public async Task PublishManyAsync<T>(IEnumerable<T> messages, CancellationToken cancellationToken) where T : class, IIntegrationEventMessage
    {
        foreach (var message in messages) await PublishAsync(message, cancellationToken);
    }
}