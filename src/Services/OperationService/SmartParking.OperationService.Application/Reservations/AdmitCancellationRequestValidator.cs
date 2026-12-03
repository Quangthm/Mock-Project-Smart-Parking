using FluentValidation;

namespace SmartParking.OperationService.Application.Reservations;

public sealed class AdmitCancellationRequestValidator : AbstractValidator<AdmitCancellationRequestCommand>
{
    public AdmitCancellationRequestValidator()
    {
        RuleFor(x => x.ReservationId).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty();
        When(x => x.Request?.ReasonMode is not null, () =>
        {
            RuleFor(x => x.Request!.ReasonMode)
                .Must(m => m is "VOLUNTARY" or "FACILITY_FAILURE")
                .WithMessage("ReasonMode must be VOLUNTARY or FACILITY_FAILURE.");
        });
    }
}
