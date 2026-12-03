using MediatR;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Persistence;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Ports;
using SmartParking.NotificationAuditService.Domain.Exceptions;

namespace SmartParking.NotificationAuditService.Application.Usecase.ReportedIssues;

public sealed class ListStaffReportedIssuesQueryHandler(
    IReportedIssueRepository issues,
    IStaffSupportScopeResolver staffScope) : IRequestHandler<ListStaffReportedIssuesQuery, IReadOnlyList<ReportedIssueDto>>
{
    public async Task<IReadOnlyList<ReportedIssueDto>> Handle(ListStaffReportedIssuesQuery query, CancellationToken ct)
    {
        var scope = await staffScope.ResolveCurrentStaffScopeAsync(ct);
        EnsureCanAccessSite(scope, query.SiteId);

        var result = await issues.ListBySiteAsync(query.SiteId, ct);
        return result.Select(ReportedIssueMapper.ToDto).ToArray();
    }

    internal static void EnsureCanAccessSite(StaffSupportScope scope, Guid siteId)
    {
        if (siteId == Guid.Empty)
            throw new NotificationDomainException("A parking site is required.");
        if (!scope.IsPlatformAdmin && !scope.SiteIds.Contains(siteId))
            throw new NotificationForbiddenException("You do not have permission to access reports for this site.");
    }
}
