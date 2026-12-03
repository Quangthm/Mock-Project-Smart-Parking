using System.Text.Json;
using MassTransit;
using Microsoft.Extensions.Logging;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Persistence;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Ports;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Services;
using SmartParking.NotificationAuditService.Domain.Entities;
using SmartParking.NotificationAuditService.Domain.Enums;
using SmartParking.PaymentService.Domain.Events;

namespace SmartParking.NotificationAuditService.Infrastructure.Consumers;

public sealed class RefundStatusNotificationConsumer(
    INotificationRepository notifications,
    INotificationDispatcher dispatcher,
    IUserIdentityLookupPort identityLookup,
    IUnitOfWork unitOfWork,
    ILogger<RefundStatusNotificationConsumer> logger) : IConsumer<RefundStatusChangedV1>
{
    public async Task Consume(ConsumeContext<RefundStatusChangedV1> context)
    {
        var msg = context.Message;
        var key = $"refund-status:{msg.RefundRequestId:N}:{msg.Status}:{msg.OccurredAt.ToUnixTimeMilliseconds()}";
        if (await notifications.GetByIdempotencyKeyAsync(key, context.CancellationToken) is not null)
            return;

        if (msg.DriverAccountId is not { } accountId || accountId == Guid.Empty)
            return;

        var identity = await identityLookup.GetByAccountIdAsync(accountId, context.CancellationToken);
        var recipientUserId = identity?.UserId is { } uid && uid != Guid.Empty ? uid : accountId;

        var title = $"Tiến độ hoàn tiền: {msg.Status}";
        var message = $"Yêu cầu hoàn {msg.Amount:N0} VND cho đơn thanh toán đang ở trạng thái {msg.Status}.";
        var payload = JsonSerializer.Serialize(new
        {
            refundRequestId = msg.RefundRequestId,
            paymentOrderId = msg.PaymentOrderId,
            sourceReferenceType = msg.SourceReferenceType,
            sourceReferenceId = msg.SourceReferenceId,
            status = msg.Status,
            amount = msg.Amount
        });

        var notification = DurableNotification.Create(
            "RefundStatusChangedV1",
            key,
            recipientUserId,
            NotificationChannel.IN_APP,
            "REFUND_STATUS_CHANGED",
            payload,
            title: title,
            message: message);

        await notifications.AddAsync(notification, context.CancellationToken);
        await unitOfWork.SaveChangesAsync(context.CancellationToken);

        try
        {
            await dispatcher.DispatchAsync(notification, context.CancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Refund notification dispatch deferred for RefundId={RefundId}", msg.RefundRequestId);
        }
    }
}
