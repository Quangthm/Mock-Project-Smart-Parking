using FluentValidation;
using SmartParking.OperationService.Domain.Incidents;

namespace SmartParking.OperationService.Application.Incidents.Commands;

public sealed class ReviewViolationFindingCommandValidator : AbstractValidator<ReviewViolationFindingCommand>
{
    public ReviewViolationFindingCommandValidator()
    {
        RuleFor(x => x.SiteId).NotEmpty().WithErrorCode("VALIDATION_ERROR");
        RuleFor(x => x.ViolationId).NotEmpty().WithErrorCode("VALIDATION_ERROR");
        RuleFor(x => x.Request).NotNull().WithErrorCode("VALIDATION_ERROR");

        When(x => x.Request is not null, () =>
        {
            RuleFor(x => x.Request.TargetStatus)
                .NotEmpty().WithErrorCode("VALIDATION_ERROR")
                .Must(v => ViolationStatus.IsValid(v?.Trim().ToUpperInvariant()))
                .WithErrorCode("VALIDATION_ERROR")
                .WithMessage("Target violation status is invalid.");

            RuleFor(x => x.Request.PermittedConsequence)
                .Must(v => PermittedViolationConsequence.IsValid(v?.Trim().ToUpperInvariant()))
                .When(x => !string.IsNullOrWhiteSpace(x.Request.PermittedConsequence))
                .WithErrorCode("VALIDATION_ERROR")
                .WithMessage("Only assistance, documented correction, or approved published obligations are permitted.");

            RuleFor(x => x.Request.Reason)
                .MaximumLength(2000).WithErrorCode("VALIDATION_ERROR")
                .When(x => x.Request.Reason is not null);

            RuleFor(x => x.Request.PublishedObligationRef)
                .MaximumLength(120).WithErrorCode("VALIDATION_ERROR")
                .When(x => x.Request.PublishedObligationRef is not null);
        });
    }
}
