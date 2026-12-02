namespace UserService.Application.Common.Interfaces.Persistence;
public sealed record VehicleRegistrationEvidenceResult(
    Guid AccountId,
    string Status,
    bool Complete,
    string? Reason,
    VehicleRegistrationEvidenceEvaluationContext EvaluationContext,
    IReadOnlyList<VehicleRegistrationPeriodEvidence> Periods);
