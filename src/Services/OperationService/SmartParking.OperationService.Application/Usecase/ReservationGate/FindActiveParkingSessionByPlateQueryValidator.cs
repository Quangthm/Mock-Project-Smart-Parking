using FluentValidation;

namespace SmartParking.OperationService.Application.Usecase.ReservationGate;

public sealed class FindActiveParkingSessionByPlateQueryValidator : AbstractValidator<FindActiveParkingSessionByPlateQuery>
{
    public FindActiveParkingSessionByPlateQueryValidator()
    {
        RuleFor(x => x.SiteId).NotEmpty();
        RuleFor(x => x.Plate).Must(GateInput.ValidPlate).WithMessage("Enter a valid vehicle plate.");
    }
}
