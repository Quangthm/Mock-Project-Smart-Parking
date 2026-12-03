namespace SmartParking.OperationService.Application.Common.Interfaces.Services;

public interface ISiteAppealAuthorizer
{
    Task<AppealSiteActor> RequireSiteAppealReviewerAsync(Guid siteId, CancellationToken ct = default);
    Task<AppealSiteActor> RequireSiteOperatorOrOwnerAsync(Guid siteId, CancellationToken ct = default);
}
