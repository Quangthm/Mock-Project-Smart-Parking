namespace SmartParking.OperationService.Application.Common.Interfaces.Services;

public interface ISiteAppealAuthorizer
{
    Task<IReadOnlyList<AppealSiteActor>> ListAppealReviewerScopesAsync(Guid siteId, CancellationToken ct = default);
    Task<AppealSiteActor> RequireSessionFineReaderAsync(Guid siteId, Guid sessionId, CancellationToken ct = default);
    Task<AppealSiteActor> RequireSiteAppealReviewerAsync(Guid siteId, Guid appealId, CancellationToken ct = default);
    Task<AppealSiteActor> RequireSiteOperatorOrOwnerAsync(Guid siteId, CancellationToken ct = default);
}
