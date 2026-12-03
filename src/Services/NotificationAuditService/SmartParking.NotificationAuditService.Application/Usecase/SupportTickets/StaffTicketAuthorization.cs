using SmartParking.NotificationAuditService.Application.Common.Interfaces.Ports;
using SmartParking.NotificationAuditService.Domain.Entities;
using SmartParking.NotificationAuditService.Domain.Exceptions;

namespace SmartParking.NotificationAuditService.Application.Usecase.SupportTickets;

internal static class StaffTicketAuthorization
{
    public static void EnsureCanAccessTicket(StaffSupportScope scope, SupportTicket ticket)
    {
        if (scope.IsPlatformAdmin)
            return;

        if (scope.IsOwner)
        {
            if (ticket.TenantId.HasValue && scope.TenantIds.Contains(ticket.TenantId.Value))
                return;
            throw new NotificationForbiddenException("You do not have permission to access this support ticket.");
        }

        // Site operator: require explicit site match when ticket targets a site, or tenant match for unscoped tenant ticket.
        if (ticket.SiteId.HasValue)
        {
            if (scope.SiteIds.Contains(ticket.SiteId.Value))
                return;
            throw new NotificationForbiddenException("You do not have permission to access tickets outside your assigned sites.");
        }

        if (ticket.TenantId.HasValue && scope.TenantIds.Contains(ticket.TenantId.Value))
            return;

        throw new NotificationForbiddenException("You do not have permission to access platform-wide support tickets.");
    }

    public static void EnsureCanListSite(StaffSupportScope scope, Guid? requestedSiteId)
    {
        if (scope.IsPlatformAdmin || scope.IsOwner || !requestedSiteId.HasValue)
            return;

        if (!scope.SiteIds.Contains(requestedSiteId.Value))
            throw new NotificationForbiddenException("You do not have permission to view tickets for this site.");
    }

    public static bool IsVisibleInList(StaffSupportScope scope, SupportTicket ticket)
    {
        if (scope.IsPlatformAdmin)
            return true;
        if (scope.IsOwner)
            return ticket.TenantId.HasValue && scope.TenantIds.Contains(ticket.TenantId.Value);
        if (ticket.SiteId.HasValue)
            return scope.SiteIds.Contains(ticket.SiteId.Value);
        return ticket.TenantId.HasValue && scope.TenantIds.Contains(ticket.TenantId.Value);
    }
}
