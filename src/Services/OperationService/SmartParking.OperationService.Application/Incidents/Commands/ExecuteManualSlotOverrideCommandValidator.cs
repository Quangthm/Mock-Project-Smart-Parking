using FluentValidation;
using SmartParking.OperationService.Domain.Incidents;

namespace SmartParking.OperationService.Application.Incidents.Commands;

public sealed class ExecuteManualSlotOverrideCommandValidator : AbstractValidator<ExecuteManualSlotOverrideCommand>
{
    public ExecuteManualSlotOverrideCommandValidator()
    {
        RuleFor(x => x.SiteId).NotEmpty().WithErrorCode("VALIDATION_ERROR");
        RuleFor(x => x.IdempotencyKey)
            .MaximumLength(128).WithErrorCode("VALIDATION_ERROR")
            .When(x => x.IdempotencyKey is not null);
        RuleFor(x => x.Request).NotNull().WithErrorCode("VALIDATION_ERROR");

        When(x => x.Request is not null, () =>
        {
            RuleFor(x => x.Request.SlotId).NotEmpty().WithErrorCode("VALIDATION_ERROR");
            RuleFor(x => x.Request.ApprovedCondition)
                .NotEmpty().WithErrorCode("VALIDATION_ERROR")
                .Must(v => SlotOverrideCondition.IsValid(v?.Trim().ToUpperInvariant()))
                .WithErrorCode("VALIDATION_ERROR")
                .WithMessage("Override condition is not an approved operational condition.");

            RuleFor(x => x.Request.Reason)
                .NotEmpty().WithErrorCode("VALIDATION_ERROR")
                .MaximumLength(2000).WithErrorCode("VALIDATION_ERROR");
        });
    }
}
