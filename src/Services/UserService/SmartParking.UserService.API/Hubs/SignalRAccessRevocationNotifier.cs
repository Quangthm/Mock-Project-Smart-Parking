using Microsoft.AspNetCore.SignalR;
using UserService.Application.Common.Interfaces.Services;

namespace UserService.API.Hubs;

/// <summary>Pushes revocation only to the exact user or account group that lost access.</summary>
public sealed class SignalRAccessRevocationNotifier(
    IHubContext<UserAccessHub> hub,
    ILogger<SignalRAccessRevocationNotifier> logger) : IAccessRevocationNotifier
{
    public async Task NotifyAsync(AccessRevocationNotification notification,
        CancellationToken cancellationToken)
    {
        var payload = new
        {
            reasonCode = notification.ReasonCode,
            scope = notification.Scope,
            occurredAtUtc = notification.OccurredAtUtc
        };

        if (notification.Scope == "USER")
        {
            await hub.Clients.Group(UserAccessHubGroups.ForUser(notification.UserId))
                .SendAsync("AccessRevoked", payload, cancellationToken);
            return;
        }

        if (notification.Scope == "ACCOUNT" && notification.AccountId is { } accountId)
        {
            await hub.Clients.Group(UserAccessHubGroups.ForAccount(accountId))
                .SendAsync("AccessRevoked", payload, cancellationToken);
            return;
        }

        logger.LogWarning("Ignored access revocation with unsupported scope {Scope}.", notification.Scope);
    }
}