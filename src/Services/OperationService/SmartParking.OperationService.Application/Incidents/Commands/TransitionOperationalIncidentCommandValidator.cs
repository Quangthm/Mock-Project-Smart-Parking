using FluentValidation;
using SmartParking.OperationService.Domain.Incidents;

namespace SmartParking.OperationService.Application.Incidents.Commands;

public sealed class TransitionOperationalIncidentCommandValidator : AbstractValidator<TransitionOperationalIncidentCommand>
{
    public TransitionOperationalIncidentCommandValidator()
    {
        RuleFor(x => x.SiteId).NotEmpty().WithErrorCode("VALIDATION_ERROR");
        RuleFor(x => x.IncidentId).NotEmpty().WithErrorCode("VALIDATION_ERROR");
        RuleFor(x => x.Request).NotNull().WithErrorCode("VALIDATION_ERROR");

        When(x => x.Request is not null, () =>
        {
            RuleFor(x => x.Request.TargetStatus)
                .NotEmpty().WithErrorCode("VALIDATION_ERROR")
                .Must(v => IncidentStatus.IsValid(v?.Trim().ToUpperInvariant()))
                .WithErrorCode("VALIDATION_ERROR")
                .WithMessage("Target incident status is invalid.");

            RuleFor(x => x.Request.Reason)
                .MaximumLength(2000).WithErrorCode("VALIDATION_ERROR")
                .When(x => x.Request.Reason is not null);

            RuleFor(x => x.Request.ResolutionNotes)
                .MaximumLength(2000).WithErrorCode("VALIDATION_ERROR")
                .When(x => x.Request.ResolutionNotes is not null);
        });
    }
}
