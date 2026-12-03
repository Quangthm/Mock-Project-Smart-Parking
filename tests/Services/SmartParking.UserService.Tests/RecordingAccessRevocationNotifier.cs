using UserService.Application.Common.Interfaces.Services;

namespace SmartParking.UserService.Tests;

internal sealed class RecordingAccessRevocationNotifier : IAccessRevocationNotifier
{
    public List<AccessRevocationNotification> Notifications { get; } = [];

    public Task NotifyAsync(AccessRevocationNotification notification, CancellationToken cancellationToken)
    {
        Notifications.Add(notification);
        return Task.CompletedTask;
    }
}