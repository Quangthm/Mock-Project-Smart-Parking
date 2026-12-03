namespace UserService.Application.Common.Interfaces.Services;

/// <summary>Scoped access revocation pushed to live connections. Never persisted.</summary>
public sealed record AccessRevocationNotification(
    Guid UserId,
    Guid? AccountId,
    string Scope,
    string ReasonCode,
    DateTimeOffset OccurredAtUtc);