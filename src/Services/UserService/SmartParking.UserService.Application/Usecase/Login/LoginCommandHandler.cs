using MediatR;
using UserService.Application.Common.Models.Exceptions;
using SmartParking.UserService.Domain.Enum;
using UserService.Application.Common.Interfaces.Persistence;
using UserService.Application.Common.Interfaces.Services;
using UserService.Application.Common.Models.JwT;
using UserService.Application.Services;

namespace UserService.Application.Usecase.Login;

public sealed class LoginCommandHandler(IUnitOfWork unitOfWork, IPasswordService passwords,
    AuthSessionService sessions, AuthenticationPolicy policy, TimeProvider clock, IMfaPolicy? mfa = null, IBotVerificationService? botVerifier = null)
    : IRequestHandler<LoginCommand, LoginResult>
{
    public async Task<LoginResult> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        if (botVerifier is not null)
        {
            await botVerifier.VerifyAsync(request.TurnstileToken, "password_login", cancellationToken);
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var user = await unitOfWork.UserRepository.GetByEmailForLoginAsync(request.Email.Trim(), cancellationToken);
        if (user is null || user.DeletedOn != null)
            return new(null, "AUTH_FAILED");
        var now = clock.GetUtcNow();
        if (user.Status == UserStatus.Locked && user.LockedUntil is not null && user.LockedUntil <= now)
        {
            // Timed brute-force locks expire automatically; administrator flags are never cleared here.
            user.Status = UserStatus.Active;
            user.LockedUntil = null;
            user.FailedLoginAttempts = 0;
        }
        var blocked = user.AdminLockedAt is not null || user.AdminDisabledAt is not null
            || user.Status != UserStatus.Active || user.LockedUntil > now
            || AccountRolePolicy.CurrentRole(user) is null;
        if (blocked)
        {
            // Only valid credentials may disclose why account access is blocked.
            if (!passwords.Verify(request.Password, user.PasswordHash)) return new(null, "AUTH_FAILED");
            if (user.AdminLockedAt is null && user.AdminDisabledAt is null && user.Status == UserStatus.Active
                && SmartParking.UserService.Domain.Entities.OperatorActivation.NeedsContactVerification(user))
            {
                SmartParking.UserService.Domain.Entities.OperatorActivation.RequireVerification(user);
                await unitOfWork.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            return new(null, SignInErrors.ForUser(user, now).Code);
        }
        if (!passwords.Verify(request.Password, user.PasswordHash))
        {
            user.FailedLoginAttempts++;
            if (user.FailedLoginAttempts >= policy.MaxFailedLoginAttempts)
            {
                user.Status = UserStatus.Locked;
                user.LockedUntil = now.AddMinutes(policy.LockoutMinutes);
            }
            user.ModifiedOn = now;
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new(null, user.Status == UserStatus.Locked ? "ACCOUNT_LOCKED" : "AUTH_FAILED");
        }
        user.FailedLoginAttempts = 0;
        user.LockedUntil = null;
        user.ModifiedOn = now;
        if (mfa is not null && await mfa.MfaEnabledAsync(user.Id!.Value, cancellationToken))
        {
            var challenge = await mfa.CreateMfaLoginChallengeAsync(user.Id.Value, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new(null, MfaChallenge: challenge);
        }
        var session = await sessions.CreateAsync(user, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(session);
    }
}
