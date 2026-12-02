using FluentValidation;

namespace SmartParking.PaymentService.Application.Usecase.Tariffs;

public sealed class UpsertSiteTariffCommandValidator : AbstractValidator<UpsertSiteTariffCommand>
{
    public UpsertSiteTariffCommandValidator()
    {
        RuleFor(x => x.SiteId).NotEmpty();
        RuleFor(x => x.VehicleType).NotEmpty();
        RuleFor(x => x.Request).NotNull();

        When(x => x.Request is not null, () =>
        {
            RuleFor(x => x.Request.Name)
                .MaximumLength(100)
                .When(x => x.Request.Name is not null);

            RuleFor(x => x.Request.FreeParkingGraceMinutes)
                .GreaterThanOrEqualTo(0)
                .When(x => x.Request.FreeParkingGraceMinutes.HasValue);

            RuleFor(x => x.Request.TimeBlocks)
                .NotEmpty()
                .WithMessage("At least one time block is required.");
        });
    }
}
