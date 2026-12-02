namespace UserService.Application.Common.Interfaces.Persistence;

public sealed record VehicleRegistrationEvidenceEvaluationContext(
    DateTimeOffset AsOfUtc,
    string SnapshotKind,
    string TemporalGuarantee);
