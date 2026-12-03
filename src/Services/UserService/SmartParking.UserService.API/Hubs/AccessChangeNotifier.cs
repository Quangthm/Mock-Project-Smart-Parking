using Microsoft.AspNetCore.SignalR;
using UserService.Application.Common.Interfaces.Persistence;
using UserService.Application.Common.Interfaces.Services;
using UserService.Application.DTOs;

namespace UserService.API.Hubs;

public sealed class AccessChangeNotifier(AccessConnections connections, IHubContext<OperatorAccessHub> hub,
    IAuthSessionStore sessions, IIdentityAccessRepository repository) : IAccessChangeNotifier
{
    public async Task NotifyAsync(OperatorAccessChanged message, CancellationToken ct)
    {
        foreach (var (id, connection) in connections.Items)
        {
            if (!await sessions.IsActiveAsync(connection.TokenId, connection.Actor, ct))
            { connections.Items.TryRemove(id, out _); connection.Abort(); continue; }
            var tenants = await repository.OwnerTenantsAsync(connection.Actor, ct);
            if (tenants.Length == 0)
            { connections.Items.TryRemove(id, out _); connection.Abort(); continue; }
            if (message.TenantIds.Any(tenants.Contains))
                await hub.Clients.Client(id).SendAsync("OperatorsChanged", cancellationToken: ct);
        }
    }
}