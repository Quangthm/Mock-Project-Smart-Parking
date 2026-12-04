using FluentValidation;
using SmartParking.NotificationAuditService.Domain.Entities;

namespace SmartParking.NotificationAuditService.Application.Usecase.SupportTickets;

public sealed class CreateSupportTicketCommandValidator : AbstractValidator<CreateSupportTicketCommand>
{
    public CreateSupportTicketCommandValidator()
    {
        RuleFor(x => x.RequesterUserId).NotEmpty();
        RuleFor(x => x.Request).NotNull();
        RuleFor(x => x.Request.Category)
            .NotEmpty()
            .Must(c => SupportTicket.SupportedCategories.Contains(c.Trim().ToUpperInvariant()))
            .WithMessage("Category must be one of GENERAL_INQUIRY, PAYMENT_DISPUTE, ACCOUNT_RECOVERY, FACILITY_COMPLAINT, SYSTEM_BUG.");
        RuleFor(x => x.Request.Subject).NotEmpty().MinimumLength(3).MaximumLength(255);
        RuleFor(x => x.Request.Description).NotEmpty().MinimumLength(5).MaximumLength(4000);
        RuleFor(x => x.Request.Priority)
            .Must(p => string.IsNullOrWhiteSpace(p) || SupportTicket.SupportedPriorities.Contains(p.Trim().ToUpperInvariant()))
            .WithMessage("Priority must be LOW, MEDIUM, HIGH, or URGENT.");
    }
}
