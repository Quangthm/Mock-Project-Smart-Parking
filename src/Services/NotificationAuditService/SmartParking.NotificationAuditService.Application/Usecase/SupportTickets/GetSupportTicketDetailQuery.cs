using MediatR;

namespace SmartParking.NotificationAuditService.Application.Usecase.SupportTickets;

public sealed record GetSupportTicketDetailQuery(Guid TicketId, Guid ActorUserId, bool IsStaff)
    : IRequest<SupportTicketDto>;
