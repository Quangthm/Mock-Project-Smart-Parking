using MediatR;

namespace SmartParking.NotificationAuditService.Application.Usecase.SupportTickets;

public sealed record ListMySupportTicketsQuery(Guid RequesterUserId, string? Status = null)
    : IRequest<IReadOnlyList<SupportTicketDto>>;
