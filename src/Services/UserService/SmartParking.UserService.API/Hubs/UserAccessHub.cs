using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using UserService.Application.Common.Interfaces.Persistence;
using UserService.Application.Common.Interfaces.Services;

namespace UserService.API.Hubs;

[Authorize]
public sealed class UserAccessHub(IAuthSessionStore sessions, ICurrentAccessStore access,
    TimeProvider clock) : Hub
{
    public override async Task OnConnectedAsync()
    {
        var cancellationToken = Context.ConnectionAborted;
        if (!Guid.TryParse(Context.User?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId) ||
            !Guid.TryParse(Context.User?.FindFirst(JwtRegisteredClaimNames.Jti)?.Value, out var tokenId) ||
            !Guid.TryParse(Context.User?.FindFirst("account_id")?.Value, out var accountId))
        {
            Context.Abort();
            return;
        }

        if (!await sessions.IsActiveAsync(tokenId, userId, accountId, cancellationToken))
        {
            Context.Abort();
            return;
        }

        // A live token is not enough: the authoritative rows may have been restricted after issuance.
        var state = await access.LoadCurrentAsync(accountId, tokenId, cancellationToken);
        var now = clock.GetUtcNow();
        if (state is null || state.User.Id != userId || state.Account.Id != accountId ||
            state.Account.UserId != userId || state.Session.UserId != userId ||
            state.Session.AccountId != accountId || state.Session.AccessTokenId != tokenId ||
            state.Session.IsRevoked || state.Session.AccessExpiresAt <= now || state.Session.ExpiresAt <= now ||
            !state.User.IsEligibleForAccess(now) || !state.Account.IsEligibleForAccess ||
            state.RoleCode is null || UserService.Application.Authorization.AccessRoles.Map(state.RoleCode) is null)
        {
            Context.Abort();
            return;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, UserAccessHubGroups.ForUser(userId),
            cancellationToken);
        await Groups.AddToGroupAsync(Context.ConnectionId, UserAccessHubGroups.ForAccount(accountId),
            cancellationToken);
        await base.OnConnectedAsync();
    }
}