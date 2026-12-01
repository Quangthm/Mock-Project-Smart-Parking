namespace SmartParking.PaymentService.Application.Common.Interfaces.Services;

public interface IRefundNotificationPublisher
{
    Task PublishRefundStatusChangedAsync(
        Guid refundRequestId,
        Guid tenantId,
        Guid paymentOrderId,
        string? sourceReferenceType,
        Guid? sourceReferenceId,
        string status,
        decimal amount,
        Guid? driverAccountId,
        DateTimeOffset occurredAt,
        CancellationToken ct = default);
}
