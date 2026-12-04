using System.Text.Json;
using MediatR;
using Microsoft.Extensions.Logging;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Persistence;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Ports;
using SmartParking.NotificationAuditService.Application.DTOs.Notifications;
using SmartParking.NotificationAuditService.Domain.Entities;
using SmartParking.NotificationAuditService.Domain.Enums;

namespace SmartParking.NotificationAuditService.Application.Usecase.Notifications.Commands.ProcessReservationNotification;

public class ProcessReservationNotificationCommandHandler
    : IRequestHandler<ProcessReservationNotificationCommand, NotificationDeliveryResult>
{
    private readonly INotificationRepository _notificationRepository;
    private readonly INotificationDispatcher _dispatcher;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<ProcessReservationNotificationCommandHandler> _logger;
    private readonly IUserIdentityLookupPort? _userIdentityPort;

    public ProcessReservationNotificationCommandHandler(
        INotificationRepository notificationRepository,
        INotificationDispatcher dispatcher,
        IUnitOfWork unitOfWork,
        ILogger<ProcessReservationNotificationCommandHandler> logger,
        IUserIdentityLookupPort? userIdentityPort = null)
    {
        _notificationRepository = notificationRepository;
        _dispatcher = dispatcher;
        _unitOfWork = unitOfWork;
        _logger = logger;
        _userIdentityPort = userIdentityPort;
    }

    public async Task<NotificationDeliveryResult> Handle(
        ProcessReservationNotificationCommand request,
        CancellationToken cancellationToken)
    {
        var recipientUserId = await ResolveRecipientUserIdAsync(request, cancellationToken);
        var idempotencyKey = $"RES_{request.EventId}_{recipientUserId}";

        // 1. Deduplication check
        var existing = await _notificationRepository.GetByIdempotencyKeyAsync(idempotencyKey, cancellationToken);
        if (existing != null)
        {
            _logger.LogInformation(
                "Duplicate reservation notification event {EventId} for user {UserId}. Acknowledging without duplication.",
                request.EventId,
                recipientUserId);

            return NotificationDeliveryResult.Duplicate(existing.Id);
        }

        // 2. Build payload and human-readable IN_APP notification text
        var confirmedAt = request.OccurredAt != default ? request.OccurredAt : DateTimeOffset.UtcNow;
        var confirmedAtIct = confirmedAt.ToOffset(TimeSpan.FromHours(7));
        var payloadData = new
        {
            reservationId = request.ReservationId,
            tenantId = request.TenantId,
            siteId = request.SiteId,
            accountId = request.AccountId,
            userId = recipientUserId,
            siteName = request.SiteName,
            slotCode = request.SlotCode,
            startTime = request.StartTime,
            endTime = request.EndTime,
            occurredAt = confirmedAt
        };
        var payloadJson = JsonSerializer.Serialize(payloadData);

        const string title = "Đặt chỗ đỗ xe thành công";
        var message = $"Đặt chỗ mã {request.ReservationId} đã được xác nhận lúc {confirmedAtIct:HH:mm dd/MM/yyyy}.";

        // 3. Create durable notification entity
        var notification = DurableNotification.Create(
            originatingEvent: "ReservationConfirmed",
            idempotencyKey: idempotencyKey,
            recipientId: recipientUserId,
            channel: NotificationChannel.IN_APP,
            templateCode: "RESERVATION_CONFIRMED",
            payload: payloadJson,
            title: title,
            message: message);

        await _notificationRepository.AddAsync(notification, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Created durable notification {NotificationId} for reservation {ReservationId}, recipient {UserId}.",
            notification.Id,
            request.ReservationId,
            recipientUserId);

        // 4. Dispatch notification through configured channel
        try
        {
            var dispatchResult = await _dispatcher.DispatchAsync(notification, cancellationToken);
            return dispatchResult;
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(
                "Unexpected delivery dispatcher error for notification {NotificationId}: {ExceptionType}. Recording failure independently.",
                notification.Id,
                ex.GetType().FullName);

            const string sanitizedError = "Delivery provider failed to send the notification.";
            notification.RecordFailure(sanitizedError);
            await _notificationRepository.UpdateAsync(notification, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return NotificationDeliveryResult.Failed(notification.Id, notification.Attempts, sanitizedError);
        }
    }

    private async Task<Guid> ResolveRecipientUserIdAsync(
        ProcessReservationNotificationCommand request,
        CancellationToken cancellationToken)
    {
        if (request.UserId is { } userId && userId != Guid.Empty)
        {
            return userId;
        }

        if (request.AccountId is { } accountId && accountId != Guid.Empty)
        {
            if (_userIdentityPort is not null)
            {
                var identity = await _userIdentityPort.GetByAccountIdAsync(accountId, cancellationToken);
                if (identity is not null && identity.UserId != Guid.Empty)
                {
                    return identity.UserId;
                }

                throw new InvalidOperationException($"Unable to resolve UserId for AccountId {accountId}.");
            }

            return accountId;
        }

        throw new InvalidOperationException("Reservation notification requires a valid UserId or AccountId.");
    }
}
