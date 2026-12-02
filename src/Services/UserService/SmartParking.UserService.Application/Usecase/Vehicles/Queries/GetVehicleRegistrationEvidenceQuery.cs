using MediatR;
using UserService.Application.Common.Interfaces.Persistence;

namespace UserService.Application.Usecase.Vehicles;

public sealed record GetVehicleRegistrationEvidenceQuery(
    Guid AccountId,
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    int Limit = VehicleRegistrationEvidenceLimits.MaximumPeriods) : IRequest<VehicleRegistrationEvidenceResult>;
