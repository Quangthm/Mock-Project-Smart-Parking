namespace SmartParking.NotificationAuditService.Application.Usecase.SupportTickets;

public sealed record SupportTicketDto(
    Guid TicketId,
    string TicketNumber,
    Guid? TenantId,
    Guid? SiteId,
    Guid RequesterId,
    string Category,
    string Subject,
    string Description,
    string Priority,
    string Status,
    Guid? AssignedTo,
    string? ResolutionNotes,
    DateTimeOffset? ResolvedAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    bool GrantsRefundAuthority,
    IReadOnlyList<SupportTicketMessageDto>? Messages = null,
    bool IsReplayed = false);
