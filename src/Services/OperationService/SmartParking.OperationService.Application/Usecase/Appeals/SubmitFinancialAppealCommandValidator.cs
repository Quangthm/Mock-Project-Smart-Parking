using FluentValidation;
using SmartParking.OperationService.Domain.Entities;

namespace SmartParking.OperationService.Application.Usecase.Appeals;

public sealed class SubmitFinancialAppealCommandValidator : AbstractValidator<SubmitFinancialAppealCommand>
{
    public SubmitFinancialAppealCommandValidator()
    {
        RuleFor(x => x.Request).NotNull();
        RuleFor(x => x.Request.TargetId).NotEmpty();
        RuleFor(x => x.Request.TargetType)
            .NotEmpty()
            .Must(t => t is FinancialAppeal.TargetPaidParkingFee
                or FinancialAppeal.TargetPaidCheckoutFine
                or FinancialAppeal.TargetIssuedUnpaidFine)
            .WithMessage("TargetType must be PAID_PARKING_FEE, PAID_CHECKOUT_FINE, or ISSUED_UNPAID_FINE.");
        RuleFor(x => x.Request.Reason).NotEmpty().MinimumLength(10).MaximumLength(2000);
        RuleFor(x => x.Request.EvidenceUrl)
            .MaximumLength(500)
            .Must(url => string.IsNullOrWhiteSpace(url) ||
                (Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
                 (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)))
            .WithMessage("EvidenceUrl must be a valid http or https URL when provided.");
        RuleFor(x => x.Request.RequestedAdjustmentAmount)
            .GreaterThan(0)
            .When(x => x.Request.RequestedAdjustmentAmount.HasValue);
    }
}
