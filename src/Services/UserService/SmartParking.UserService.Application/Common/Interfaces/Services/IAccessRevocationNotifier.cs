namespace UserService.Application.Common.Interfaces.Services;

public interface IAccessRevocationNotifier
{
    Task NotifyAsync(AccessRevocationNotification notification, CancellationToken cancellationToken);
}