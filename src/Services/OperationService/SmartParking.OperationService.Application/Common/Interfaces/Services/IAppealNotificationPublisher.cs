namespace SmartParking.OperationService.Application.Common.Interfaces.Services;

public interface IAppealNotificationPublisher
{
    Task PublishStatusChangedAsync(
        Guid appealId,
        string appealNumber,
        Guid tenantId,
        Guid siteId,
        Guid driverAccountId,
        string status,
        string? resolutionMode,
        decimal? approvedAmount,
        Guid? refundRequestId,
        string? refundStatus,
        string? decisionNote,
        DateTimeOffset occurredAt,
        CancellationToken ct = default);
}
