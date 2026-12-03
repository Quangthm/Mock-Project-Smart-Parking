using SmartParking.NotificationAuditService.Domain.Entities;

namespace SmartParking.NotificationAuditService.Application.Common.Interfaces.Persistence;

public interface IReportedIssueRepository
{
    Task AddAsync(ReportedIssue issue, CancellationToken ct = default);
    Task<ReportedIssue?> GetByIdForRequesterAsync(Guid issueId, Guid requesterId, CancellationToken ct = default);
    Task<ReportedIssue?> GetByIdForSiteAsync(Guid issueId, Guid siteId, CancellationToken ct = default);
    Task<IReadOnlyList<ReportedIssue>> ListByRequesterAsync(Guid requesterId, CancellationToken ct = default);
    Task<IReadOnlyList<ReportedIssue>> ListBySiteAsync(Guid siteId, CancellationToken ct = default);
}
