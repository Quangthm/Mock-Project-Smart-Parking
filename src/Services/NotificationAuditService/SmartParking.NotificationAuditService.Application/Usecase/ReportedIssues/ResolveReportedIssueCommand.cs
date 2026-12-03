using MediatR;

namespace SmartParking.NotificationAuditService.Application.Usecase.ReportedIssues;

public sealed record ResolveReportedIssueCommand(
    Guid IssueId,
    Guid SiteId,
    Guid StaffUserId,
    Guid StaffAccountId) : IRequest<ReportedIssueDto>;
