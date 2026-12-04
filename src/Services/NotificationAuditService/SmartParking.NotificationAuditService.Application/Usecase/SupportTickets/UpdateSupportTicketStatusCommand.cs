using MediatR;

namespace SmartParking.NotificationAuditService.Application.Usecase.SupportTickets;

public sealed record UpdateSupportTicketStatusCommand(
    Guid TicketId,
    Guid StaffUserId,
    string Status,
    string? ResolutionNotes) : IRequest<SupportTicketDto>;
