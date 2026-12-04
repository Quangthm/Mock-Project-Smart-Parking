using MediatR;

namespace SmartParking.NotificationAuditService.Application.Usecase.SupportTickets;

public sealed record ListStaffSupportTicketsQuery(
    string? Status = null,
    string? Category = null,
    Guid? SiteId = null) : IRequest<IReadOnlyList<SupportTicketDto>>;
