using SmartParking.NotificationAuditService.Domain.Entities;

namespace SmartParking.NotificationAuditService.Application.Usecase.ReportedIssues;

public static class ReportedIssueMapper
{
    public static ReportedIssueDto ToDto(ReportedIssue issue) =>
        new(
            issue.Id,
            issue.RequesterId,
            issue.SiteId,
            issue.ReporterName,
            issue.ReporterPhone,
            issue.IssueType,
            issue.Description,
            issue.Status,
            issue.ResolvedById,
            issue.ResolvedByName,
            issue.CreatedAt,
            issue.ResolvedAt);
}
