namespace SmartParking.NotificationAuditService.Application.Usecase.ReportedIssues;

public sealed record CreateReportedIssueRequest(
    Guid SiteId,
    string ReporterName,
    string ReporterPhone,
    string IssueType,
    string Description);
