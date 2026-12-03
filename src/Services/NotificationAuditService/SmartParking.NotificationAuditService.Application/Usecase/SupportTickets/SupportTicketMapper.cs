using SmartParking.NotificationAuditService.Domain.Entities;

namespace SmartParking.NotificationAuditService.Application.Usecase.SupportTickets;

internal static class SupportTicketMapper
{
    public static SupportTicketDto ToDto(SupportTicket t, bool includeMessages = false, bool isReplayed = false) =>
        new(
            t.Id,
            t.TicketNumber,
            t.TenantId,
            t.SiteId,
            t.RequesterId,
            t.Category,
            t.Subject,
            t.Description,
            t.Priority,
            t.Status,
            t.AssignedTo,
            t.ResolutionNotes,
            t.ResolvedAt,
            t.CreatedAt,
            t.UpdatedAt,
            GrantsRefundAuthority: false,
            Messages: includeMessages
                ? t.Messages
                    .OrderBy(m => m.CreatedAt)
                    .Select(m => new SupportTicketMessageDto(m.Id, m.TicketId, m.SenderId, m.SenderRole, m.Message, m.CreatedAt))
                    .ToArray()
                : null,
            IsReplayed: isReplayed);
}
