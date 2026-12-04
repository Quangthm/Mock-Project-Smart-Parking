using FluentValidation;
using SmartParking.PaymentService.Domain.Entities;

namespace SmartParking.PaymentService.Application.Usecase.Refunds;

public sealed class TransitionRefundCommandValidator : AbstractValidator<TransitionRefundCommand>
{
    public TransitionRefundCommandValidator()
    {
        RuleFor(x => x.RefundId).NotEmpty();
        RuleFor(x => x.Status)
            .NotEmpty()
            .Must(status =>
            {
                var normalized = status.Trim().ToUpperInvariant();
                return normalized is RefundRequest.StatusApproved
                    or RefundRequest.StatusSubmitted
                    or RefundRequest.StatusCompleted
                    or RefundRequest.StatusRejected;
            })
            .WithMessage("Status must be REFUND_APPROVED, REFUND_SUBMITTED, REFUND_COMPLETED, or REJECTED.");
    }
}
