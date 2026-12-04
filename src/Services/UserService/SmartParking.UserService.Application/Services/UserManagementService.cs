using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using SmartParking.NotificationAuditService.Application.Contracts.Audit;
using SmartParking.UserService.Domain.Entities;
using SmartParking.UserService.Domain.Enum;
using UserService.Application.Authorization;
using UserService.Application.Common.Interfaces.MessageBroker;
using UserService.Application.Common.Interfaces.Persistence;
using UserService.Application.Common.Interfaces.Services;
using UserService.Application.Common.Models.Exceptions;
using UserService.Application.DTOs;

namespace UserService.Application.Services;

public sealed class UserManagementService(IIdentityWorkflowStore db, TimeProvider clock,
    IAccountAuthorizationService authorization, ICorrelationIdAccessor? correlationIdAccessor = null,
    IEventPublisher? eventPublisher = null, IAccessRevocationNotifier? revocationNotifier = null,
    ILogger<UserManagementService>? logger = null)
    : IUserManagementService
{
    private static AuthException Error(string code, string message, int status = 400) =>
        new(code, message, status);

    private static void Validate(object body)
    {
        var errors = new List<ValidationResult>();
        if (!Validator.TryValidateObject(body, new ValidationContext(body), errors, true))
            throw Error("VALIDATION_FAILED", string.Join(" ", errors.Select(e => e.ErrorMessage)));
    }

    private static string NormalizeStatus(string status)
    {
        if (string.IsNullOrEmpty(status)) return status;
        var parts = status.Split('_', StringSplitOptions.RemoveEmptyEntries);
        var first = parts[0].ToLowerInvariant();
        var rest = string.Concat(parts.Skip(1)
            .Select(p => char.ToUpperInvariant(p[0]) + p[1..].ToLowerInvariant()));
        return first + rest;
    }

    private static string EffectiveStatus(User user)
    {
        if (user.IsAdminDisabled || user.Status == UserStatus.Inactive) return "disabled";
        if (user.IsAdminLocked || user.Status == UserStatus.Locked) return "locked";
        return NormalizeStatus(user.Status.ToString());
    }

    private static bool IsProtectedAdmin(User user) =>
        user.Accounts.Any(a => a.DeletedOn == null
            && (a.RoleCode == "ADMIN" || a.RoleCode == "PLATFORM_ADMIN"));

    private static ManagedUserDto Result(User user) => new(user.Id!.Value, user.FullName,
        user.Email, user.Phone,
        user.Accounts.Where(a => a.DeletedOn == null)
            .Select(a => AccessRoles.Map(a.RoleCode)).OfType<string>().Distinct().Order().ToArray(),
        EffectiveStatus(user), user.CreatedOn, user.LockedUntil,
        user.IsAdminLocked, user.AdminLockedAt, user.AdminLockedReason,
        user.IsAdminDisabled, user.AdminDisabledAt, user.AdminDisabledReason,
        IsProtectedAdmin(user),
        user.Accounts.Where(a => a.DeletedOn == null).OrderBy(a => a.Id).Select(a =>
            new ManagedAccountDto(a.Id!.Value, AccessRoles.Map(a.RoleCode) ?? a.RoleCode,
                a.RoleCode, NormalizeStatus(a.Status), a.TenantId, a.SiteId,
                a.IsAdminDisabled, a.AdminDisabledAt, a.AdminDisabledReason, a.CreatedOn)).ToArray());

    private async Task<CurrentAccessContext> RequireAdmin(Guid id, CancellationToken ct,
        bool lockRows = false)
    {
        var actor = await authorization.RequireAdminAsync(id, lockRows, ct);
        if (!await db.IsActiveAdminAsync(id, ct))
            throw Error("FORBIDDEN", "Active Admin access is required.", 403);
        return actor;
    }

    private static string? ResolveIdempotencyKey(string? header, string? body)
    {
        var fromHeader = string.IsNullOrWhiteSpace(header) ? null : header.Trim();
        var fromBody = string.IsNullOrWhiteSpace(body) ? null : body.Trim();
        if (fromHeader is not null && fromHeader.Length > 128 || fromBody is not null && fromBody.Length > 128)
            throw Error("VALIDATION_FAILED", "Idempotency key must be at most 128 characters.");
        if (fromHeader is not null && fromBody is not null
            && !string.Equals(fromHeader, fromBody, StringComparison.Ordinal))
            throw Error("VALIDATION_FAILED", "Idempotency-Key header and body must match.");
        return fromHeader ?? fromBody;
    }

    private static string Fingerprint(string scope, Guid userId, Guid? accountId, string action,
        string reason)
    {
        var raw = $"{scope}|{userId}|{accountId}|{action}|{reason}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));
    }

    private static string UserSnapshot(User user) => JsonSerializer.Serialize(new
    {
        userStatus = NormalizeStatus(user.Status.ToString()),
        isAdminLocked = user.IsAdminLocked,
        adminLockedAt = user.AdminLockedAt,
        isAdminDisabled = user.IsAdminDisabled,
        adminDisabledAt = user.AdminDisabledAt
    });

    private static string AccountSnapshot(User user, Account account) => JsonSerializer.Serialize(new
    {
        userStatus = NormalizeStatus(user.Status.ToString()),
        isAdminLocked = user.IsAdminLocked,
        adminLockedAt = user.AdminLockedAt,
        isAdminDisabled = user.IsAdminDisabled,
        adminDisabledAt = user.AdminDisabledAt,
        accountId = account.Id,
        roleCode = account.RoleCode,
        accountStatus = NormalizeStatus(account.Status),
        accountAdminDisabled = account.IsAdminDisabled,
        accountAdminDisabledAt = account.AdminDisabledAt
    });

    private static UserAccessAuditEvent AuditEvent(Guid adminId, CurrentAccessContext actor,
        Guid targetUserId, Guid? targetAccountId, string scope, string action, string priorState,
        string resultingState, string reason, string? idempotencyKey, string fingerprint,
        int revokedSessionCount, string? correlationId, DateTimeOffset now) => new()
    {
        EventId = Guid.NewGuid(),
        ActorUserId = adminId,
        ActorRole = actor.RoleCode,
        TargetUserId = targetUserId,
        TargetAccountId = targetAccountId,
        Scope = scope,
        Action = action,
        PriorStateJson = priorState,
        ResultingStateJson = resultingState,
        Reason = reason,
        IdempotencyKey = idempotencyKey,
        RequestFingerprint = fingerprint,
        CorrelationId = correlationId,
        RevokedSessionCount = revokedSessionCount,
        OccurredAt = now
    };

    private string? CorrelationId() => Activity.Current?.Id ?? correlationIdAccessor?.CorrelationId;

    private static AuditProjectionEvent Projection(UserAccessAuditEvent audit, string scope, Guid userId,
        Guid? accountId, string reason, string prior, string resulting) => new()
    {
        EventId = audit.EventId,
        OriginatingService = "UserService",
        ActorId = audit.ActorUserId,
        ActorRole = audit.ActorRole,
        Action = audit.Action,
        ResourceType = scope == "ACCOUNT" ? "Account" : "User",
        ResourceId = accountId ?? userId,
        Details = JsonSerializer.Serialize(new
        {
            scope,
            targetUserId = userId,
            targetAccountId = accountId,
            reason,
            priorState = prior,
            resultingState = resulting,
            revokedSessionCount = audit.RevokedSessionCount,
            correlationId = audit.CorrelationId
        }),
        OccurredAt = audit.OccurredAt,
        CorrelationId = audit.CorrelationId
    };

    private static AccessRevocationNotification? Revocation(string action, Guid userId, Guid? accountId,
        DateTimeOffset now) => action switch
    {
        "LOCK_USER" => new(userId, null, "USER", "USER_LOCKED", now),
        "DISABLE_USER" => new(userId, null, "USER", "USER_DISABLED", now),
        "DISABLE_ACCOUNT" when accountId is not null => new(userId, accountId, "ACCOUNT",
            "ACCOUNT_DISABLED", now),
        _ => null
    };

    private async Task EmitRevocationAsync(AccessRevocationNotification notification,
        CancellationToken ct)
    {
        if (revocationNotifier is null) return;
        try
        {
            await revocationNotifier.NotifyAsync(notification, ct);
        }
        catch (Exception exception)
        {
            // Post-commit best effort: live notification failure must never surface as a failed write.
            logger?.LogWarning(exception, "Access revocation notification failed for user {UserId}.",
                notification.UserId);
        }
    }

    public async Task<ManagedUsersPage> ListAsync(Guid adminId, UserSearchDto query, CancellationToken ct)
    {
        Validate(query);
        await RequireAdmin(adminId, ct);
        var (items, total) = await db.SearchUsersAsync(query, ct);
        return new(items.Select(Result).ToList(), total, query.Page, query.PageSize);
    }

    public async Task<ManagedUserDetail> GetAsync(Guid adminId, Guid id, CancellationToken ct)
    {
        await RequireAdmin(adminId, ct);
        var user = await db.FindManagedUserAsync(id, ct)
            ?? throw Error("USER_NOT_FOUND", "User was not found.", 404);
        var activity = await db.ReadLoginActivityAsync(id, ct);
        return new(Result(user), activity);
    }

    public async Task<ManagedUserDto> SetStatusAsync(Guid adminId, Guid id,
        UserStatusActionRequest body, string? idempotencyKey, CancellationToken ct)
    {
        Validate(body);
        var reason = body.Reason.Trim();
        if (reason.Length == 0)
            throw Error("VALIDATION_FAILED", "Reason is required.");
        var key = ResolveIdempotencyKey(idempotencyKey, body.IdempotencyKey);
        var now = clock.GetUtcNow();

        await using var tx = await db.BeginTransactionAsync(ct);
        var actor = await RequireAdmin(adminId, ct, true);
        var user = await db.LockTargetUserAndAccountsAsync(id, ct);
        if (user is null || user.DeletedOn is not null)
            throw Error("USER_NOT_FOUND", "User was not found.", 404);
        if (id == adminId || IsProtectedAdmin(user))
            throw Error("ADMIN_ACCOUNT_PROTECTED",
                "Admin accounts cannot be changed through user management.", 409);

        var fingerprint = Fingerprint("USER", id, null, body.Action, reason);
        if (key is not null)
        {
            var existing = await db.FindAuditEventByIdempotencyKeyAsync(adminId, key, ct);
            if (existing is not null)
            {
                if (existing.RequestFingerprint != fingerprint)
                    throw Error("IDEMPOTENCY_CONFLICT",
                        "Idempotency key was already used for different input.", 409);
                return Result(user);
            }
        }

        if (user.Status is not (UserStatus.Active or UserStatus.Locked))
            throw Error("INVALID_STATUS_TRANSITION",
                "Verification or owner approval must complete before managing access.", 409);

        var prior = UserSnapshot(user);
        var revoked = 0;
        switch (body.Action)
        {
            case "LOCK_USER":
                if (user.AdminLockedAt is not null)
                    throw Error("INVALID_STATUS_TRANSITION", "User is already locked.", 409);
                user.AdminLockedAt = now;
                user.AdminLockedReason = reason;
                revoked = await db.RevokeActiveSessionsForUserAsync(id, ct);
                break;
            case "UNLOCK_USER":
                if (user.AdminLockedAt is null)
                    throw Error("INVALID_STATUS_TRANSITION", "User is not locked.", 409);
                user.AdminLockedAt = null;
                user.AdminLockedReason = null;
                OperatorActivation.RequireVerification(user);
                break;
            case "DISABLE_USER":
                if (user.AdminDisabledAt is not null)
                    throw Error("INVALID_STATUS_TRANSITION", "User is already disabled.", 409);
                user.AdminDisabledAt = now;
                user.AdminDisabledReason = reason;
                revoked = await db.RevokeActiveSessionsForUserAsync(id, ct);
                break;
            case "RE_ENABLE_USER":
                if (user.AdminDisabledAt is null)
                    throw Error("INVALID_STATUS_TRANSITION", "User is not disabled.", 409);
                user.AdminDisabledAt = null;
                user.AdminDisabledReason = null;
                OperatorActivation.RequireVerification(user);
                break;
        }

        user.AccessVersion++;
        user.ModifiedOn = now;
        var resulting = UserSnapshot(user);
        var audit = AuditEvent(adminId, actor, id, null, "USER", body.Action, prior,
            resulting, reason, key, fingerprint, revoked, CorrelationId(), now);
        db.Stage(audit);
        if (eventPublisher is not null)
            await eventPublisher.PublishAsync(Projection(audit, "USER", id, null, reason, prior, resulting), ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        if (Revocation(body.Action, id, null, now) is { } revocation)
            await EmitRevocationAsync(revocation, ct);
        return Result(user);
    }

    public async Task<ManagedUserDto> SetAccountStatusAsync(Guid adminId, Guid id, Guid accountId,
        AccountStatusActionRequest body, string? idempotencyKey, CancellationToken ct)
    {
        Validate(body);
        var reason = body.Reason.Trim();
        if (reason.Length == 0)
            throw Error("VALIDATION_FAILED", "Reason is required.");
        var key = ResolveIdempotencyKey(idempotencyKey, body.IdempotencyKey);
        var now = clock.GetUtcNow();

        await using var tx = await db.BeginTransactionAsync(ct);
        var actor = await RequireAdmin(adminId, ct, true);
        var user = await db.LockTargetUserAndAccountsAsync(id, ct);
        if (user is null || user.DeletedOn is not null)
            throw Error("USER_NOT_FOUND", "User was not found.", 404);
        if (id == adminId || IsProtectedAdmin(user))
            throw Error("ADMIN_ACCOUNT_PROTECTED",
                "Admin accounts cannot be changed through user management.", 409);
        var account = user.Accounts.SingleOrDefault(a => a.Id == accountId && a.DeletedOn == null);
        if (account is null)
            throw Error("ACCOUNT_NOT_FOUND", "Account was not found.", 404);

        var fingerprint = Fingerprint("ACCOUNT", id, accountId, body.Action, reason);
        if (key is not null)
        {
            var existing = await db.FindAuditEventByIdempotencyKeyAsync(adminId, key, ct);
            if (existing is not null)
            {
                if (existing.RequestFingerprint != fingerprint)
                    throw Error("IDEMPOTENCY_CONFLICT",
                        "Idempotency key was already used for different input.", 409);
                return Result(user);
            }
        }

        var prior = AccountSnapshot(user, account);
        var revoked = 0;
        switch (body.Action)
        {
            case "DISABLE_ACCOUNT":
                if (account.Status != "ACTIVE" || account.AdminDisabledAt is not null)
                    throw Error("INVALID_STATUS_TRANSITION",
                        "Account is not active or is already disabled.", 409);
                account.AdminDisabledAt = now;
                account.AdminDisabledReason = reason;
                account.ModifiedOn = now;
                revoked = await db.RevokeActiveSessionsForAccountAsync(id, accountId, ct);
                break;
            case "RE_ENABLE_ACCOUNT":
                if (account.Status != "ACTIVE" || account.AdminDisabledAt is null)
                    throw Error("INVALID_STATUS_TRANSITION",
                        "Account is not active or is not disabled.", 409);
                account.AdminDisabledAt = null;
                account.AdminDisabledReason = null;
                account.ModifiedOn = now;
                break;
        }

        user.AccessVersion++;
        user.ModifiedOn = now;
        var resulting = AccountSnapshot(user, account);
        var audit = AuditEvent(adminId, actor, id, accountId, "ACCOUNT", body.Action, prior,
            resulting, reason, key, fingerprint, revoked, CorrelationId(), now);
        db.Stage(audit);
        if (eventPublisher is not null)
            await eventPublisher.PublishAsync(
                Projection(audit, "ACCOUNT", id, accountId, reason, prior, resulting), ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        if (Revocation(body.Action, id, accountId, now) is { } revocation)
            await EmitRevocationAsync(revocation, ct);
        return Result(user);
    }
}