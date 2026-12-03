using MediatR;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Persistence;
using SmartParking.NotificationAuditService.Domain.Entities;

namespace SmartParking.NotificationAuditService.Application.Usecase.ReportedIssues;

public sealed class CreateReportedIssueCommandHandler(
    IReportedIssueRepository issues,
    IUnitOfWork unitOfWork) : IRequestHandler<CreateReportedIssueCommand, ReportedIssueDto>
{
    public async Task<ReportedIssueDto> Handle(CreateReportedIssueCommand command, CancellationToken ct)
    {
        var request = command.Request;
        var issue = ReportedIssue.Create(
            Guid.NewGuid(),
            command.RequesterId,
            request.SiteId,
            request.ReporterName,
            request.ReporterPhone,
            request.IssueType,
            request.Description,
            DateTimeOffset.UtcNow);

        await issues.AddAsync(issue, ct);
        await unitOfWork.SaveChangesAsync(ct);
        return ReportedIssueMapper.ToDto(issue);
    }
}
