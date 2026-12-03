using FluentValidation;
using SmartParking.NotificationAuditService.Domain.Entities;

namespace SmartParking.NotificationAuditService.Application.Usecase.SupportTickets;

public sealed class UpdateSupportTicketStatusCommandValidator : AbstractValidator<UpdateSupportTicketStatusCommand>
{
    public UpdateSupportTicketStatusCommandValidator()
    {
        RuleFor(x => x.TicketId).NotEmpty();
        RuleFor(x => x.StaffUserId).NotEmpty();
        RuleFor(x => x.Status)
            .NotEmpty()
            .Must(status =>
            {
                var normalized = status.Trim().ToUpperInvariant();
                return normalized is SupportTicket.StatusInProgress
                    or SupportTicket.StatusWaitingForCustomer
                    or SupportTicket.StatusResolved
                    or SupportTicket.StatusClosed;
            })
            .WithMessage("Status must be IN_PROGRESS, WAITING_FOR_CUSTOMER, RESOLVED, or CLOSED.");
        RuleFor(x => x.ResolutionNotes).MaximumLength(2000);
    }
}
