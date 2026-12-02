using FluentValidation;

namespace SmartParking.PaymentService.Application.Usecase.Tariffs;

public sealed class GetSiteTariffsQueryValidator : AbstractValidator<GetSiteTariffsQuery>
{
    public GetSiteTariffsQueryValidator()
    {
        RuleFor(x => x.SiteId).NotEmpty();
    }
}
