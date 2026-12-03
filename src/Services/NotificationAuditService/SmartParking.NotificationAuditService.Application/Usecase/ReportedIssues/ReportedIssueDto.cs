namespace SmartParking.NotificationAuditService.Application.Usecase.ReportedIssues;

public sealed record ReportedIssueDto(
    Guid Id,
    Guid RequesterId,
    Guid SiteId,
    string ReporterName,
    string ReporterPhone,
    string IssueType,
    string Description,
    string Status,
    Guid? ResolvedById,
    string? ResolvedByName,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ResolvedAt);
