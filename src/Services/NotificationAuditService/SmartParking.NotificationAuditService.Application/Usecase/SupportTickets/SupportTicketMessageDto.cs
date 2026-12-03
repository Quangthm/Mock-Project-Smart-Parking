namespace SmartParking.NotificationAuditService.Application.Usecase.SupportTickets;

public sealed record SupportTicketMessageDto(
    Guid Id,
    Guid TicketId,
    Guid SenderId,
    string SenderRole,
    string Message,
    DateTimeOffset CreatedAt);
