using MediatR;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Persistence;

namespace SmartParking.NotificationAuditService.Application.Usecase.ReportedIssues;

public sealed class DeleteMyReportedIssueCommandHandler(
    IReportedIssueRepository issues,
    IUnitOfWork unitOfWork) : IRequestHandler<DeleteMyReportedIssueCommand, bool>
{
    public async Task<bool> Handle(DeleteMyReportedIssueCommand command, CancellationToken ct)
    {
        var issue = await issues.GetByIdForRequesterAsync(command.IssueId, command.RequesterId, ct)
            ?? throw new KeyNotFoundException($"Reported issue '{command.IssueId}' was not found.");

        issue.HideFromRequester(command.RequesterId, DateTimeOffset.UtcNow);
        await unitOfWork.SaveChangesAsync(ct);
        return true;
    }
}
