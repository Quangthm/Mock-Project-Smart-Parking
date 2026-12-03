using Microsoft.EntityFrameworkCore;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Persistence;
using SmartParking.NotificationAuditService.Domain.Entities;
using SmartParking.NotificationAuditService.Persistence.Context;

namespace SmartParking.NotificationAuditService.Persistence.Repositories;

public sealed class ReportedIssueRepository(NotificationAuditDbContext db) : IReportedIssueRepository
{
    public async Task AddAsync(ReportedIssue issue, CancellationToken ct = default) =>
        await db.ReportedIssues.AddAsync(issue, ct);

    public Task<ReportedIssue?> GetByIdForRequesterAsync(Guid issueId, Guid requesterId, CancellationToken ct = default) =>
        db.ReportedIssues.FirstOrDefaultAsync(issue => issue.Id == issueId && issue.RequesterId == requesterId, ct);

    public Task<ReportedIssue?> GetByIdForSiteAsync(Guid issueId, Guid siteId, CancellationToken ct = default) =>
        db.ReportedIssues.FirstOrDefaultAsync(issue => issue.Id == issueId && issue.SiteId == siteId, ct);

    public async Task<IReadOnlyList<ReportedIssue>> ListByRequesterAsync(Guid requesterId, CancellationToken ct = default) =>
        await db.ReportedIssues.AsNoTracking()
            .Where(issue => issue.RequesterId == requesterId && issue.DeletedAt == null)
            .OrderByDescending(issue => issue.CreatedAt)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<ReportedIssue>> ListBySiteAsync(Guid siteId, CancellationToken ct = default) =>
        await db.ReportedIssues.AsNoTracking()
            .Where(issue => issue.SiteId == siteId)
            .OrderByDescending(issue => issue.CreatedAt)
            .ToListAsync(ct);
}
