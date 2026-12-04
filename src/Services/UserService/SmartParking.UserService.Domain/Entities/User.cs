using SmartParking.UserService.Domain.Enum;
using SmartParking.UserService.Domain.ValueObjects;
using UserService.Domain.Base;
using System.Collections.Generic;

namespace SmartParking.UserService.Domain.Entities;

public class User : BaseEntity
{
    public string? Phone { get; set; }

    public string? Email { get; set; }

    public string PasswordHash { get; set; } = string.Empty;

    public string FullName { get; set; } = string.Empty;
    public long AccessVersion { get; set; }
    public string? CompanyName { get; set; }
    public DateTimeOffset? EmailVerifiedAt { get; set; }
    public DateTimeOffset? PhoneVerifiedAt { get; set; }

    /// <summary>
    /// The existing stored avatar representation, preserved verbatim on profile reads.
    /// </summary>
    /// <remarks>
    /// Profile input cannot assign or remove this value. Media mutation is a separate slice.
    /// </remarks>
    public string? AvatarUrl { get; set; }
    public Guid? AvatarAssetId { get; set; }

    public UserStatus Status { get; set; }

    public int FailedLoginAttempts { get; set; }

    public DateTimeOffset? LockedUntil { get; set; }

    public DateTimeOffset? AdminLockedAt { get; set; }

    public string? AdminLockedReason { get; set; }

    public DateTimeOffset? AdminDisabledAt { get; set; }

    public string? AdminDisabledReason { get; set; }

    public bool IsAdminLocked => AdminLockedAt is not null;

    public bool IsAdminDisabled => AdminDisabledAt is not null;

    public ICollection<Account> Accounts { get; set; } = [];

    public bool IsEligibleForAccess(DateTimeOffset now) =>
        DeletedOn is null
        && Status == UserStatus.Active
        && AdminLockedAt is null
        && AdminDisabledAt is null
        && (LockedUntil is null || LockedUntil <= now);

    /// <summary>
    /// Applies a self-service display-name change.
    /// </summary>
    /// <exception cref="ArgumentException">The name is not an acceptable display name.</exception>
    public void UpdateFullName(string fullName)
    {
        if (!ProfileName.IsValid(fullName))
            throw new ArgumentException("The display name is not acceptable.", nameof(fullName));
        FullName = ProfileName.Normalize(fullName);
    }

}
