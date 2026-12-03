namespace SmartParking.OperationService.Application.Reservations;

public sealed record CancellationEligibilityView(
    Guid ReservationId,
    string ReservationStatus,
    bool Eligible,
    string? BlockedReasonCode,
    string? BlockedReasonMessage,
    string? EffectiveMode,
    bool FacilityFailureEligible,
    DateTimeOffset? FacilityFailureEarnedAt,
    bool RefundEligible,
    DateTimeOffset? RefundCutoffAt,
    string RefundTermsSummary,
    bool IsCurrentlyRestricted,
    DateTimeOffset? CurrentRestrictedUntil);
