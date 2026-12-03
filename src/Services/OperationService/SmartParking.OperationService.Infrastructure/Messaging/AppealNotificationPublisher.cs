using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SmartParking.OperationService.Application.Common.Interfaces.Services;
using SmartParking.OperationService.Application.Contracts.Appeals;

namespace SmartParking.OperationService.Infrastructure.Messaging;

public sealed class AppealNotificationPublisher(
    IServiceProvider services,
    ILogger<AppealNotificationPublisher> logger) : IAppealNotificationPublisher
{
    public async Task PublishStatusChangedAsync(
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
        CancellationToken ct = default)
    {
        var publisher = services.GetService<IPublishEndpoint>();
        if (publisher is null)
            return;

        try
        {
            await publisher.Publish(
                new AppealStatusChangedV1(
                    appealId,
                    appealNumber,
                    tenantId,
                    siteId,
                    driverAccountId,
                    status,
                    resolutionMode,
                    approvedAmount,
                    refundRequestId,
                    refundStatus,
                    decisionNote,
                    occurredAt),
                ct);
        }
        catch (Exception ex)
        {
            // Delivery failure must never roll back the committed appeal decision (08-notifications-reporting.md).
            logger.LogWarning(ex, "Failed to publish AppealStatusChangedV1 for AppealId={AppealId}", appealId);
        }
    }
}
