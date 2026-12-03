using FluentValidation;
using SmartParking.OperationService.Domain.Incidents;

namespace SmartParking.OperationService.Application.Incidents.Commands;

public sealed class ReportSuspectedViolationCommandValidator : AbstractValidator<ReportSuspectedViolationCommand>
{
    public ReportSuspectedViolationCommandValidator()
    {
        RuleFor(x => x.SiteId).NotEmpty().WithErrorCode("VALIDATION_ERROR");
        RuleFor(x => x.IdempotencyKey)
            .MaximumLength(128).WithErrorCode("VALIDATION_ERROR")
            .When(x => x.IdempotencyKey is not null);
        RuleFor(x => x.Request).NotNull().WithErrorCode("VALIDATION_ERROR");

        When(x => x.Request is not null, () =>
        {
            RuleFor(x => x.Request.ObservedSlotId).NotEmpty().WithErrorCode("VALIDATION_ERROR");
            RuleFor(x => x.Request.ViolationCategory)
                .NotEmpty().WithErrorCode("VALIDATION_ERROR")
                .Must(v => ViolationCategory.IsValid(v?.Trim().ToUpperInvariant()))
                .WithErrorCode("VALIDATION_ERROR")
                .WithMessage("Violation category is unsupported.");

            RuleFor(x => x.Request.LprConfidence)
                .InclusiveBetween(0m, 1m).WithErrorCode("VALIDATION_ERROR")
                .When(x => x.Request.LprConfidence.HasValue);

            RuleFor(x => x.Request.Notes)
                .MaximumLength(2000).WithErrorCode("VALIDATION_ERROR")
                .When(x => x.Request.Notes is not null);
        });
    }
}
