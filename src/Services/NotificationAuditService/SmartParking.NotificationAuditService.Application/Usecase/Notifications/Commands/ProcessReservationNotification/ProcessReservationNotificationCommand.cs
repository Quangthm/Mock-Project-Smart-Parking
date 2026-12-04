using MediatR;
using SmartParking.NotificationAuditService.Application.DTOs.Notifications;

namespace SmartParking.NotificationAuditService.Application.Usecase.Notifications.Commands.ProcessReservationNotification;

public record ProcessReservationNotificationCommand : IRequest<NotificationDeliveryResult>
{
    public Guid EventId { get; init; }
    public Guid ReservationId { get; init; }
    public Guid? AccountId { get; init; }
    public Guid? UserId { get; init; }
    public Guid TenantId { get; init; }
    public Guid SiteId { get; init; }
    public string SiteName { get; init; } = string.Empty;
    public string SlotCode { get; init; } = string.Empty;
    public DateTimeOffset StartTime { get; init; }
    public DateTimeOffset EndTime { get; init; }
    public DateTimeOffset OccurredAt { get; init; }

    // Backward-compatibility alias for existing unit tests
    public Guid DriverId
    {
        get => UserId ?? AccountId ?? Guid.Empty;
        init => UserId = value;
    }
}
