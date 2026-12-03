using MediatR;

namespace SmartParking.NotificationAuditService.Application.Usecase.ReportedIssues;

public sealed record CreateReportedIssueCommand(
    Guid RequesterId,
    CreateReportedIssueRequest Request) : IRequest<ReportedIssueDto>;
