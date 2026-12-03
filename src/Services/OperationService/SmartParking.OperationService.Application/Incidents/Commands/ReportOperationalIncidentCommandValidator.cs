using FluentValidation;
using SmartParking.OperationService.Domain.Incidents;

namespace SmartParking.OperationService.Application.Incidents.Commands;

public sealed class ReportOperationalIncidentCommandValidator : AbstractValidator<ReportOperationalIncidentCommand>
{
    public ReportOperationalIncidentCommandValidator()
    {
        RuleFor(x => x.SiteId)
            .NotEmpty().WithErrorCode("VALIDATION_ERROR");

        RuleFor(x => x.IdempotencyKey)
            .MaximumLength(128).WithErrorCode("VALIDATION_ERROR")
            .When(x => x.IdempotencyKey is not null);

        RuleFor(x => x.Request)
            .NotNull().WithErrorCode("VALIDATION_ERROR");

        When(x => x.Request is not null, () =>
        {
            RuleFor(x => x.Request.IncidentType)
                .NotEmpty().WithErrorCode("VALIDATION_ERROR")
                .Must(v => IncidentType.IsValid(v?.Trim().ToUpperInvariant()))
                .WithErrorCode("VALIDATION_ERROR")
                .WithMessage("Incident type is unsupported.");

            RuleFor(x => x.Request.Description)
                .NotEmpty().WithErrorCode("VALIDATION_ERROR")
                .MaximumLength(4000).WithErrorCode("VALIDATION_ERROR");

            RuleFor(x => x.Request.EvidenceUrl)
                .MaximumLength(500).WithErrorCode("VALIDATION_ERROR")
                .When(x => x.Request.EvidenceUrl is not null);
        });
    }
}
