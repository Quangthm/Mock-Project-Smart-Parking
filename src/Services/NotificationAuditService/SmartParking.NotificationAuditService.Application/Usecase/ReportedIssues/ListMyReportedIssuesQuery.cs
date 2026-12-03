using MediatR;

namespace SmartParking.NotificationAuditService.Application.Usecase.ReportedIssues;

public sealed record ListMyReportedIssuesQuery(Guid RequesterId) : IRequest<IReadOnlyList<ReportedIssueDto>>;
