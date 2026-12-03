namespace SmartParking.OperationService.Application.Common.Interfaces.Services;

public sealed record AppealSiteActor(Guid UserId, Guid TenantId, Guid SiteId, string Role);
