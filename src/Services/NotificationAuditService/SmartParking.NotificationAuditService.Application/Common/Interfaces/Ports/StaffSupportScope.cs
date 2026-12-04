namespace SmartParking.NotificationAuditService.Application.Common.Interfaces.Ports;

public sealed record StaffSupportScope(
    bool IsPlatformAdmin,
    bool IsOwner,
    IReadOnlySet<Guid> TenantIds,
    IReadOnlySet<Guid> SiteIds);
