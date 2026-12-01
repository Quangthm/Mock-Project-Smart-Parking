using MediatR;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Persistence;

namespace SmartParking.NotificationAuditService.Application.Usecase.SupportTickets;

public sealed class ListMySupportTicketsQueryHandler(ISupportTicketRepository tickets)
    : IRequestHandler<ListMySupportTicketsQuery, IReadOnlyList<SupportTicketDto>>
{
    public async Task<IReadOnlyList<SupportTicketDto>> Handle(ListMySupportTicketsQuery query, CancellationToken ct)
    {
        var list = await tickets.ListByRequesterAsync(query.RequesterUserId, query.Status, ct);
        return list.Select(t => SupportTicketMapper.ToDto(t)).ToArray();
    }
}
