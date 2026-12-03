using FluentValidation;

namespace SmartParking.PaymentService.Application.Usecase.ParkingRevenue;

public sealed class GetParkingRevenueQueryValidator : AbstractValidator<GetParkingRevenueQuery>
{
    public GetParkingRevenueQueryValidator()
    {
        RuleFor(query => query.SiteId).NotEmpty();
        RuleFor(query => query.To)
            .Must((query, to) => !query.From.HasValue || !to.HasValue || query.From.Value <= to.Value)
            .WithMessage("from must be less than or equal to to.");
    }
}
