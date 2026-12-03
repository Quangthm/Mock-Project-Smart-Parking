using FluentValidation;

namespace SmartParking.NotificationAuditService.Application.Usecase.Notifications.Commands.ProcessReservationNotification;

public class ProcessReservationNotificationCommandValidator : AbstractValidator<ProcessReservationNotificationCommand>
{
    public ProcessReservationNotificationCommandValidator()
    {
        RuleFor(x => x.EventId)
            .NotEmpty().WithMessage("EventId is required.");

        RuleFor(x => x.ReservationId)
            .NotEmpty().WithMessage("ReservationId is required.");

        RuleFor(x => x)
            .Must(x => (x.UserId.HasValue && x.UserId.Value != Guid.Empty) ||
                       (x.AccountId.HasValue && x.AccountId.Value != Guid.Empty))
            .WithMessage("UserId or AccountId is required.");
    }
}
