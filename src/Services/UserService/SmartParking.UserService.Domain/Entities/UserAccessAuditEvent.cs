namespace SmartParking.UserService.Domain.Entities;

/// <summary>
/// Originating audit record for an administrator access restriction action.
/// </summary>
public class UserAccessAuditEvent
{
    public Guid EventId { get; set; }

    public Guid ActorUserId { get; set; }

    public string ActorRole { get; set; } = string.Empty;

    public Guid TargetUserId { get; set; }

    public Guid? TargetAccountId { get; set; }

    public string Scope { get; set; } = string.Empty;

    public string Action { get; set; } = string.Empty;

    public string PriorStateJson { get; set; } = "{}";

    public string ResultingStateJson { get; set; } = "{}";

    public string Reason { get; set; } = string.Empty;

    public string? IdempotencyKey { get; set; }

    public string? RequestFingerprint { get; set; }

    public string? CorrelationId { get; set; }

    public int RevokedSessionCount { get; set; }

    public DateTimeOffset OccurredAt { get; set; }
}