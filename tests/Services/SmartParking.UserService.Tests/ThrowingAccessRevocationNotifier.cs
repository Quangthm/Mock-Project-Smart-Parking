using UserService.Application.Common.Interfaces.Services;

namespace SmartParking.UserService.Tests;

internal sealed class ThrowingAccessRevocationNotifier : IAccessRevocationNotifier
{
    public Task NotifyAsync(AccessRevocationNotification notification, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("signalr unavailable");
}