namespace SmartParking.OperationService.Domain.Reservations;

public sealed record CancellationEligibilityEvaluation(
    bool Eligible,
    string? BlockedReasonCode,
    string? BlockedReasonMessage,
    string? EffectiveMode,
    bool FacilityFailureEligible,
    DateTimeOffset? FacilityFailureEarnedAt,
    bool RefundEligible,
    DateTimeOffset? RefundCutoffAt,
    string RefundTermsSummary);
