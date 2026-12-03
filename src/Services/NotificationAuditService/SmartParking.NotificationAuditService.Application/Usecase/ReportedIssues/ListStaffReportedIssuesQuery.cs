using MediatR;

namespace SmartParking.NotificationAuditService.Application.Usecase.ReportedIssues;

public sealed record ListStaffReportedIssuesQuery(Guid SiteId) : IRequest<IReadOnlyList<ReportedIssueDto>>;
