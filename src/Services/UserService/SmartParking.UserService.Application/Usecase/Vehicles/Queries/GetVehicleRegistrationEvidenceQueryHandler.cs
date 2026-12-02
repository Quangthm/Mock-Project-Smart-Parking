using MediatR;
using UserService.Application.Common.Interfaces.Persistence;

namespace UserService.Application.Usecase.Vehicles;

public sealed class GetVehicleRegistrationEvidenceQueryHandler(
    IVehicleRepository vehicles,
    TimeProvider clock) : IRequestHandler<GetVehicleRegistrationEvidenceQuery, VehicleRegistrationEvidenceResult>
{
    public Task<VehicleRegistrationEvidenceResult> Handle(
        GetVehicleRegistrationEvidenceQuery request,
        CancellationToken ct)
    {
        var asOfUtc = clock.GetUtcNow();
        return vehicles.ReadRegistrationEvidenceAsync(
            request.AccountId,
            request.FromUtc,
            request.ToUtc,
            request.Limit,
            asOfUtc,
            ct);
    }
}
