using MediatR;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Persistence;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Ports;
using SmartParking.NotificationAuditService.Domain.Exceptions;

namespace SmartParking.NotificationAuditService.Application.Usecase.SupportTickets;

public sealed class GetSupportTicketDetailQueryHandler(
    ISupportTicketRepository tickets,
    IStaffSupportScopeResolver? staffScope = null)
    : IRequestHandler<GetSupportTicketDetailQuery, SupportTicketDto>
{
    public async Task<SupportTicketDto> Handle(GetSupportTicketDetailQuery query, CancellationToken ct)
    {
        var ticket = await tickets.GetByIdWithMessagesAsync(query.TicketId, ct)
            ?? throw new KeyNotFoundException($"Support ticket '{query.TicketId}' not found.");

        if (!query.IsStaff && ticket.RequesterId != query.ActorUserId)
            throw new NotificationForbiddenException("You do not have permission to view this support ticket.");

        if (query.IsStaff && staffScope is not null)
        {
            var scope = await staffScope.ResolveCurrentStaffScopeAsync(ct);
            StaffTicketAuthorization.EnsureCanAccessTicket(scope, ticket);
        }

        return SupportTicketMapper.ToDto(ticket, includeMessages: true);
    }
}
