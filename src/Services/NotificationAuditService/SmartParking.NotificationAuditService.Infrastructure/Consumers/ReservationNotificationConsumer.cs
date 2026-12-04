using MassTransit;
using MediatR;
using Microsoft.Extensions.Logging;
using SmartParking.NotificationAuditService.Application.Usecase.Notifications.Commands.ProcessReservationNotification;
using SmartParking.OperationService.Application.Reservations;

namespace SmartParking.NotificationAuditService.Infrastructure.Consumers;

public class ReservationNotificationConsumer : IConsumer<ReservationConfirmedV1>
{
    private readonly IMediator _mediator;
    private readonly ILogger<ReservationNotificationConsumer> _logger;

    public ReservationNotificationConsumer(
        IMediator mediator,
        ILogger<ReservationNotificationConsumer> logger)
    {
        _mediator = mediator;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<ReservationConfirmedV1> context)
    {
        var message = context.Message;

        _logger.LogInformation(
            "Consuming ReservationConfirmedV1 event {EventId} for reservation {ReservationId}, account {AccountId}, user {UserId}.",
            message.EventId,
            message.ReservationId,
            message.AccountId,
            message.UserId);

        var command = new ProcessReservationNotificationCommand
        {
            EventId = message.EventId,
            ReservationId = message.ReservationId,
            AccountId = message.AccountId,
            UserId = message.UserId,
            TenantId = message.TenantId,
            SiteId = message.SiteId,
            OccurredAt = message.ConfirmedAt
        };

        var result = await _mediator.Send(command, context.CancellationToken);

        if (result.IsDuplicate)
        {
            _logger.LogInformation(
                "Consumer acknowledged duplicate reservation notification event {EventId}.",
                message.EventId);
        }
        else if (result.Success)
        {
            _logger.LogInformation(
                "Consumer successfully processed reservation notification for event {EventId} (NotificationId: {NotificationId}).",
                message.EventId,
                result.NotificationId);
        }
        else
        {
            _logger.LogWarning(
                "Reservation notification for event {EventId} resulted in delivery failure: {ErrorMessage}. Persisted independently.",
                message.EventId,
                result.ErrorMessage);
        }
    }
}
