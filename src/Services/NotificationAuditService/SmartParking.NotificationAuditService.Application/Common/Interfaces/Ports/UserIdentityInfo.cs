namespace SmartParking.NotificationAuditService.Application.Common.Interfaces.Ports;

public sealed record UserIdentityInfo(
    Guid AccountId,
    Guid UserId,
    string? FullName,
    string? RoleCode);
