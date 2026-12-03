using MediatR;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Persistence;

namespace SmartParking.NotificationAuditService.Application.Usecase.ReportedIssues;

public sealed class ListMyReportedIssuesQueryHandler(IReportedIssueRepository issues)
    : IRequestHandler<ListMyReportedIssuesQuery, IReadOnlyList<ReportedIssueDto>>
{
    public async Task<IReadOnlyList<ReportedIssueDto>> Handle(ListMyReportedIssuesQuery query, CancellationToken ct)
    {
        var result = await issues.ListByRequesterAsync(query.RequesterId, ct);
        return result.Select(ReportedIssueMapper.ToDto).ToArray();
    }
}
