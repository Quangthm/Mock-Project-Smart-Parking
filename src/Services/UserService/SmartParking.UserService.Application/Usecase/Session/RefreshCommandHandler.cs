using MediatR;
using UserService.Application.Common.Interfaces.Persistence;
using UserService.Application.Common.Interfaces.Services;
using UserService.Application.Common.Models.Exceptions;
using UserService.Application.DTOs;
using UserService.Application.Services;

namespace UserService.Application.Usecase.Session;

public sealed class RefreshCommandHandler(IUnitOfWork unitOfWork, IAuthSessionStore sessions,
    AuthSessionService auth, TimeProvider clock) : IRequestHandler<RefreshCommand, UserSessionDto>
{
    public async Task<UserSessionDto> Handle(RefreshCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
            throw new AuthException("MISSING_REFRESH_TOKEN", "Refresh token is required.", 400);
        var now = clock.GetUtcNow();
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var session = await sessions.FindByRefreshHashAsync(AuthSessionService.HashRefreshToken(request.RefreshToken), cancellationToken);
        if (session is null || session.IsRevoked || session.ExpiresAt <= now)
            throw AuthException.InvalidToken();
        // Lock users -> accounts (ordered) so an Administrator mutation and a refresh
        // serialize in the same order and observe the same access state.
        var user = await unitOfWork.UserRepository.LockUserAndAccountsForRefreshAsync(session.UserId, cancellationToken);
        if (user is null || !user.IsEligibleForAccess(now))
            throw AuthException.InvalidToken();
        // Only the persisted session's Account is relevant: disabling one Account
        // must not stop another Account's session from refreshing.
        var account = user.Accounts.SingleOrDefault(a => a.Id == session.AccountId
            && a.DeletedOn is null && a.Status == "ACTIVE" && a.AdminDisabledAt is null
            && AccountRolePolicy.CurrentRole(a) is not null);
        if (account is null)
            throw AuthException.InvalidToken();
        var result = await auth.RotateAsync(user, session, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }
}