using MediatR;

namespace SmartParking.NotificationAuditService.Application.Usecase.SupportTickets;

public sealed record AddSupportTicketMessageCommand(
    Guid TicketId,
    Guid SenderId,
    string SenderRole,
    bool IsStaff,
    string Message) : IRequest<SupportTicketDto>;
