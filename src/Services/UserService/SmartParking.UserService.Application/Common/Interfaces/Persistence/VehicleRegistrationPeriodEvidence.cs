namespace UserService.Application.Common.Interfaces.Persistence;

public sealed record VehicleRegistrationPeriodEvidence(
    Guid PeriodId,
    string CanonicalPlate,
    string VehicleType,
    DateTimeOffset RegisteredAt,
    DateTimeOffset? RemovedAt,
    bool HasContradictoryOwnership);
