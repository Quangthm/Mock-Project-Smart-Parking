using MassTransit;
using Microsoft.Extensions.Logging;
using SmartParking.PaymentService.Application.Common.Interfaces.Services;
using SmartParking.PaymentService.Domain.Events;

namespace SmartParking.PaymentService.Infrastructure.Adapters.Messaging;

public sealed class RefundNotificationPublisher(
    IPublishEndpoint publishEndpoint,
    ILogger<RefundNotificationPublisher> logger) : IRefundNotificationPublisher
{
    public async Task PublishRefundStatusChangedAsync(
        Guid refundRequestId,
        Guid tenantId,
        Guid paymentOrderId,
        string? sourceReferenceType,
        Guid? sourceReferenceId,
        string status,
        decimal amount,
        Guid? driverAccountId,
        DateTimeOffset occurredAt,
        CancellationToken ct = default)
    {
        try
        {
            await publishEndpoint.Publish(
                new RefundStatusChangedV1(
                    refundRequestId,
                    tenantId,
                    paymentOrderId,
                    sourceReferenceType,
                    sourceReferenceId,
                    status,
                    amount,
                    driverAccountId,
                    occurredAt),
                ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to publish RefundStatusChangedV1 for RefundId={RefundId}", refundRequestId);
        }
    }
}
