namespace UserService.Application.Authorization;

public sealed record PublicationEvidence(Guid SiteId, Guid TenantId, string LotType, Guid? AdditionalSiteOwnerId = null, DateTimeOffset? OwnerReviewedAt = null);