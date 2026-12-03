namespace SmartParking.OperationService.Domain.Entities;

public sealed class FinancialAppealHistory
{
    private FinancialAppealHistory() { }

    public Guid Id { get; private set; }
    public Guid AppealId { get; private set; }
    public Guid ActorId { get; private set; }
    public string ActorRole { get; private set; } = string.Empty;
    public string? FromStatus { get; private set; }
    public string ToStatus { get; private set; } = string.Empty;
    public string Action { get; private set; } = string.Empty;
    public string? Note { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public static FinancialAppealHistory Record(
        Guid appealId,
        Guid actorId,
        string actorRole,
        string? fromStatus,
        string toStatus,
        string action,
        string? note,
        DateTimeOffset createdAt) =>
        new()
        {
            Id = Guid.NewGuid(),
            AppealId = appealId,
            ActorId = actorId,
            ActorRole = actorRole,
            FromStatus = fromStatus,
            ToStatus = toStatus,
            Action = action,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
            CreatedAt = createdAt
        };
}
