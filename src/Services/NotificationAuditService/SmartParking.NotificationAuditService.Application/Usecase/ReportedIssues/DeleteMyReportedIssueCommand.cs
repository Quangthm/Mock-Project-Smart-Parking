using MediatR;

namespace SmartParking.NotificationAuditService.Application.Usecase.ReportedIssues;

public sealed record DeleteMyReportedIssueCommand(Guid IssueId, Guid RequesterId) : IRequest<bool>;
