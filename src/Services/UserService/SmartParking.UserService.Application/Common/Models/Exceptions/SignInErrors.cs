using SmartParking.UserService.Domain.Enum;
namespace UserService.Application.Common.Models.Exceptions;
public static class SignInErrors
{
    public static AuthException ForStatus(UserStatus status) => ForCode(status switch
    {
        UserStatus.PendingApproval => "ACCOUNT_PENDING_APPROVAL",
        UserStatus.PendingVerification => "ACCOUNT_PENDING_VERIFICATION",
        UserStatus.Rejected => "ACCOUNT_REJECTED",
        UserStatus.Inactive => "ACCOUNT_INACTIVE",
        UserStatus.Locked => "ACCOUNT_LOCKED",
        _ => "ACCOUNT_ACCESS_DENIED"
    });

    /// <summary>
    /// Maps an already-established access block to its administrator-visible reason.
    /// </summary>
    public static AuthException ForUser(SmartParking.UserService.Domain.Entities.User user, DateTimeOffset now)
    {
        if (user.AdminDisabledAt is not null) return ForCode("USER_DISABLED");
        if (user.AdminLockedAt is not null) return ForCode("ACCOUNT_LOCKED");
        if (user.Status != UserStatus.Active) return ForStatus(user.Status);
        if (user.LockedUntil > now) return ForCode("ACCOUNT_LOCKED");
        if (user.Accounts.Any(a => a.DeletedOn is null && a.AdminDisabledAt is not null))
            return ForCode("ACCOUNT_DISABLED");
        return ForStatus(user.Status);
    }
    public static AuthException ForCode(string? code) => new(code ?? "AUTH_FAILED", code switch
    {
        "ACCOUNT_PENDING_APPROVAL" => "Your account has not been approved yet. Please wait for administrator approval before signing in.",
        "ACCOUNT_PENDING_VERIFICATION" => "Your account has not been verified yet. Please complete contact verification before signing in.",
        "ACCOUNT_REJECTED" => "Your account application was rejected. Please contact the administrator.",
        "ACCOUNT_INACTIVE" => "Your account is inactive. Please contact the administrator to restore access.",
        "ACCOUNT_ACCESS_DENIED" => "Your account has not been granted access. Please contact the administrator.",
        "ACCOUNT_LOCKED" => "Account is locked.",
        "USER_DISABLED" => "Your account has been disabled by an administrator.",
        "ACCOUNT_DISABLED" => "This role account is disabled. Please contact an administrator.",
        "MFA_REQUIRED" => "Use OTP sign-in with your authenticator code.",
        _ => "Invalid email or password."
    }, code is "ACCOUNT_PENDING_APPROVAL" or "ACCOUNT_PENDING_VERIFICATION" or "ACCOUNT_REJECTED" or
        "ACCOUNT_INACTIVE" or "ACCOUNT_ACCESS_DENIED" or "ACCOUNT_LOCKED" or "USER_DISABLED" or "ACCOUNT_DISABLED" ? 403 : 401);
}
