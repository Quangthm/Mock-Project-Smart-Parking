using FluentValidation;

namespace SmartParking.NotificationAuditService.Application.Usecase.SupportTickets;

public sealed class AddSupportTicketMessageCommandValidator : AbstractValidator<AddSupportTicketMessageCommand>
{
    public AddSupportTicketMessageCommandValidator()
    {
        RuleFor(x => x.TicketId).NotEmpty();
        RuleFor(x => x.SenderId).NotEmpty();
        RuleFor(x => x.Message).NotEmpty().MaximumLength(4000);
    }
}
