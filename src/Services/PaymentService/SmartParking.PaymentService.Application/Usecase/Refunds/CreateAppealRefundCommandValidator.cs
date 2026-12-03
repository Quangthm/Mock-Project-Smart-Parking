using FluentValidation;

namespace SmartParking.PaymentService.Application.Usecase.Refunds;

public sealed class CreateAppealRefundCommandValidator : AbstractValidator<CreateAppealRefundCommand>
{
    public CreateAppealRefundCommandValidator()
    {
        RuleFor(x => x.Request).NotNull();
        RuleFor(x => x.Request.AppealId).NotEmpty();
        RuleFor(x => x.Request.PaymentOrderId).NotEmpty();
        RuleFor(x => x.Request.CollectionId).NotEmpty();
        RuleFor(x => x.Request.DriverAccountId).NotEmpty();
        RuleFor(x => x.Request.Amount).GreaterThan(0);
        RuleFor(x => x.Request.IdempotencyKey).NotEmpty().MaximumLength(255);
        RuleFor(x => x.Request.Reason).NotEmpty().MaximumLength(2000);
    }
}
