using FluentValidation;

namespace SmartParking.OperationService.Application.Usecase.Appeals;

public sealed class DecideFinancialAppealCommandValidator : AbstractValidator<DecideFinancialAppealCommand>
{
    public DecideFinancialAppealCommandValidator()
    {
        RuleFor(x => x.SiteId).NotEmpty();
        RuleFor(x => x.AppealId).NotEmpty();
        RuleFor(x => x.Request).NotNull();
        RuleFor(x => x.Request.Decision)
            .NotEmpty()
            .Must(d => string.Equals(d, "ACCEPTED", StringComparison.OrdinalIgnoreCase)
                || string.Equals(d, "REJECTED", StringComparison.OrdinalIgnoreCase))
            .WithMessage("Decision must be ACCEPTED or REJECTED.");
        RuleFor(x => x.Request.DecisionNote).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.Request.ApprovedAdjustmentAmount)
            .GreaterThan(0)
            .When(x => x.Request.ApprovedAdjustmentAmount.HasValue);
    }
}
