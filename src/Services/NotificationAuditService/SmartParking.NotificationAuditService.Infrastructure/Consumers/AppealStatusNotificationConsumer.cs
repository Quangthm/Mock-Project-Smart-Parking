using System.Text.Json;
using MassTransit;
using Microsoft.Extensions.Logging;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Persistence;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Ports;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Services;
using SmartParking.NotificationAuditService.Domain.Entities;
using SmartParking.NotificationAuditService.Domain.Enums;
using SmartParking.OperationService.Application.Contracts.Appeals;

namespace SmartParking.NotificationAuditService.Infrastructure.Consumers;

public sealed class AppealStatusNotificationConsumer(
    INotificationRepository notifications,
    INotificationDispatcher dispatcher,
    IUserIdentityLookupPort identityLookup,
    IUnitOfWork unitOfWork,
    ILogger<AppealStatusNotificationConsumer> logger) : IConsumer<AppealStatusChangedV1>
{
    public async Task Consume(ConsumeContext<AppealStatusChangedV1> context)
    {
        var msg = context.Message;
        var key = $"appeal-status:{msg.AppealId:N}:{msg.Status}:{msg.OccurredAt.ToUnixTimeMilliseconds()}";
        if (await notifications.GetByIdempotencyKeyAsync(key, context.CancellationToken) is not null)
            return;

        var identity = await identityLookup.GetByAccountIdAsync(msg.DriverAccountId, context.CancellationToken);
        var recipientUserId = identity?.UserId is { } uid && uid != Guid.Empty ? uid : msg.DriverAccountId;
        if (recipientUserId == Guid.Empty)
            return;

        var title = $"Cập nhật khiếu nại {msg.AppealNumber}: {msg.Status}";
        var message = msg.Status switch
        {
            "SUBMITTED" => $"Hồ sơ khiếu nại {msg.AppealNumber} đã được tiếp nhận.",
            "IN_REVIEW" => $"Hồ sơ khiếu nại {msg.AppealNumber} đang được xem xét.",
            "ACCEPTED" => msg.RefundRequestId.HasValue
                ? $"Khiếu nại {msg.AppealNumber} đã được chấp thuận. Yêu cầu hoàn tiền đã được chuyển sang bộ phận thanh toán."
                : $"Khiếu nại {msg.AppealNumber} đã được chấp thuận ({msg.ResolutionMode ?? "APPROVED"}).",
            "REJECTED" => string.IsNullOrWhiteSpace(msg.DecisionNote)
                ? $"Khiếu nại {msg.AppealNumber} đã bị từ chối."
                : $"Khiếu nại {msg.AppealNumber} bị từ chối: {msg.DecisionNote}",
            _ => $"Trạng thái khiếu nại {msg.AppealNumber}: {msg.Status}"
        };

        var payload = JsonSerializer.Serialize(new
        {
            appealId = msg.AppealId,
            appealNumber = msg.AppealNumber,
            status = msg.Status,
            resolutionMode = msg.ResolutionMode,
            approvedAmount = msg.ApprovedAmount,
            refundRequestId = msg.RefundRequestId,
            refundStatus = msg.RefundStatus
        });

        var notification = DurableNotification.Create(
            "AppealStatusChangedV1",
            key,
            recipientUserId,
            NotificationChannel.IN_APP,
            "APPEAL_STATUS_CHANGED",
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
            logger.LogWarning(ex, "Appeal notification dispatch deferred for AppealId={AppealId}", msg.AppealId);
        }
    }
}
