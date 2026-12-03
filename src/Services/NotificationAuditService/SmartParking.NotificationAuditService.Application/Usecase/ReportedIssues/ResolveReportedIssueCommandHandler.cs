using MediatR;
using SmartParking.NotificationAuditService.Application.Common.Exceptions;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Persistence;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Ports;
using SmartParking.NotificationAuditService.Domain.Exceptions;

namespace SmartParking.NotificationAuditService.Application.Usecase.ReportedIssues;

public sealed class ResolveReportedIssueCommandHandler(
    IReportedIssueRepository issues,
    IStaffSupportScopeResolver staffScope,
    IUserIdentityLookupPort identityLookup,
    IUnitOfWork unitOfWork) : IRequestHandler<ResolveReportedIssueCommand, ReportedIssueDto>
{
    public async Task<ReportedIssueDto> Handle(ResolveReportedIssueCommand command, CancellationToken ct)
    {
        var scope = await staffScope.ResolveCurrentStaffScopeAsync(ct);
        ListStaffReportedIssuesQueryHandler.EnsureCanAccessSite(scope, command.SiteId);

        var issue = await issues.GetByIdForSiteAsync(command.IssueId, command.SiteId, ct)
            ?? throw new KeyNotFoundException($"Reported issue '{command.IssueId}' was not found.");

        if (command.StaffUserId == Guid.Empty || command.StaffAccountId == Guid.Empty)
            throw new NotificationForbiddenException("A verified staff identity is required to resolve reports.");

        var staff = await identityLookup.GetByAccountIdAsync(command.StaffAccountId, ct);
        if (staff is null || staff.UserId != command.StaffUserId || string.IsNullOrWhiteSpace(staff.FullName))
            throw new NotificationDependencyUnavailableException(
                "STAFF_IDENTITY_UNAVAILABLE",
                "The staff identity could not be verified. Please retry after identity service recovers.");

        issue.Resolve(command.StaffUserId, staff.FullName, DateTimeOffset.UtcNow);
        await unitOfWork.SaveChangesAsync(ct);
        return ReportedIssueMapper.ToDto(issue);
    }
}
