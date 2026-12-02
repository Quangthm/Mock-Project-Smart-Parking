using FluentValidation;

namespace UserService.Application.Usecase.Vehicles;

public sealed class GetVehicleRegistrationEvidenceQueryValidator : AbstractValidator<GetVehicleRegistrationEvidenceQuery>
{
    public GetVehicleRegistrationEvidenceQueryValidator()
    {
        RuleFor(query => query.AccountId).NotEmpty();
        RuleFor(query => query.Limit).InclusiveBetween(1, VehicleRegistrationEvidenceLimits.MaximumPeriods);
        RuleFor(query => query.FromUtc).NotEqual(default(DateTimeOffset));
        RuleFor(query => query.ToUtc).GreaterThan(query => query.FromUtc);
    }
}
