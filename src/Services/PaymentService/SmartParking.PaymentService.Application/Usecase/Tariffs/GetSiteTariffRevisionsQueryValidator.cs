using FluentValidation;

namespace SmartParking.PaymentService.Application.Usecase.Tariffs;

public sealed class GetSiteTariffRevisionsQueryValidator : AbstractValidator<GetSiteTariffRevisionsQuery>
{
    public GetSiteTariffRevisionsQueryValidator()
    {
        RuleFor(x => x.SiteId).NotEmpty();
        RuleFor(x => x.VehicleType).NotEmpty();
    }
}
