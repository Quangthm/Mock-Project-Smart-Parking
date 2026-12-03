using FluentValidation;
using SmartParking.OperationService.Domain.Incidents;

namespace SmartParking.OperationService.Application.Incidents.Commands;

public sealed class RecoverReservationConflictCommandValidator : AbstractValidator<RecoverReservationConflictCommand>
{
    public RecoverReservationConflictCommandValidator()
    {
        RuleFor(x => x.SiteId).NotEmpty().WithErrorCode("VALIDATION_ERROR");
        RuleFor(x => x.ReservationId).NotEmpty().WithErrorCode("VALIDATION_ERROR");
        RuleFor(x => x.IdempotencyKey)
            .MaximumLength(128).WithErrorCode("VALIDATION_ERROR")
            .When(x => x.IdempotencyKey is not null);
        RuleFor(x => x.Request).NotNull().WithErrorCode("VALIDATION_ERROR");

        When(x => x.Request is not null, () =>
        {
            RuleFor(x => x.Request.Action)
                .NotEmpty().WithErrorCode("VALIDATION_ERROR")
                .Must(v => ConflictRecoveryAction.IsValid(v?.Trim().ToUpperInvariant()))
                .WithErrorCode("VALIDATION_ERROR")
                .WithMessage("Conflict recovery action is invalid.");

            RuleFor(x => x.Request.CandidateSlotId)
                .NotEmpty().WithErrorCode("VALIDATION_ERROR")
                .When(x => string.Equals(x.Request.Action?.Trim(), ConflictRecoveryAction.AssignAlternative, StringComparison.OrdinalIgnoreCase));

            RuleFor(x => x.Request.Reason)
                .NotEmpty().WithErrorCode("VALIDATION_ERROR")
                .MaximumLength(2000).WithErrorCode("VALIDATION_ERROR");
        });
    }
}
