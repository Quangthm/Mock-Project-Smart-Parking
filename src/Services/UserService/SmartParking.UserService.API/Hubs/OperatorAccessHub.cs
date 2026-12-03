using System.IdentityModel.Tokens.Jwt;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using UserService.Application.Common.Interfaces.Persistence;
using UserService.Application.Common.Interfaces.Services;
using UserService.Application.DTOs;
using UserService.Application.Usecase.IdentityAccess;

namespace UserService.API.Hubs;

[Authorize(Roles = "owner")]
public sealed class OperatorAccessHub(AccessConnections connections, IAuthSessionStore sessions,
    IIdentityAccessRepository repository, ISender sender) : Hub
{
    public override async Task OnConnectedAsync()
    {
        if (!Guid.TryParse(Context.User?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var actor) ||
            !Guid.TryParse(Context.User?.FindFirst(JwtRegisteredClaimNames.Jti)?.Value, out var token) ||
            !await sessions.IsActiveAsync(token, actor, Context.ConnectionAborted) ||
            (await repository.OwnerTenantsAsync(actor, Context.ConnectionAborted)).Length == 0)
        { Context.Abort(); return; }
        connections.Items[Context.ConnectionId] = new(actor, token, Context.Abort);
        await base.OnConnectedAsync();
    }
    // Clients must call on connection/reconnection. SignalR hints are never durable state.
    public async Task<IReadOnlyList<OperatorDto>> Reload()
    {
        if (!connections.Items.TryGetValue(Context.ConnectionId, out var connection) ||
            !await sessions.IsActiveAsync(connection.TokenId, connection.Actor, Context.ConnectionAborted))
        { Context.Abort(); throw new HubException("Session expired. Sign in again."); }
        return await sender.Send(new ListOperatorsQuery(connection.Actor), Context.ConnectionAborted);
    }
    public override Task OnDisconnectedAsync(Exception? exception)
    {
        connections.Items.TryRemove(Context.ConnectionId, out _);
        return base.OnDisconnectedAsync(exception);
    }
}