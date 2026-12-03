using MediatR;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Persistence;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Ports;

namespace SmartParking.NotificationAuditService.Application.Usecase.SupportTickets;

public sealed class ListStaffSupportTicketsQueryHandler(
    ISupportTicketRepository tickets,
    IStaffSupportScopeResolver? staffScope = null)
    : IRequestHandler<ListStaffSupportTicketsQuery, IReadOnlyList<SupportTicketDto>>
{
    public async Task<IReadOnlyList<SupportTicketDto>> Handle(ListStaffSupportTicketsQuery query, CancellationToken ct)
    {
        var scope = staffScope is null ? null : await staffScope.ResolveCurrentStaffScopeAsync(ct);
        if (scope is not null)
            StaffTicketAuthorization.EnsureCanListSite(scope, query.SiteId);

        var list = await tickets.ListForStaffAsync(query.Status, query.Category, query.SiteId, ct);
        if (scope is not null)
            list = list.Where(t => StaffTicketAuthorization.IsVisibleInList(scope, t)).ToArray();

        return list.Select(t => SupportTicketMapper.ToDto(t)).ToArray();
    }
}
