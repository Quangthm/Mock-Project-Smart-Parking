namespace SmartParking.OperationService.Application.Reservations;

public sealed record CancellationStatusView(
    Guid CancellationRequestId,
    Guid ReservationId,
    string RequestedMode,
    string State,
    string AccountCheck,
    string? OutcomeCode,
    string? ResolvedReason,
    bool RefundRequested,
    DateTimeOffset? RestrictedUntil,
    DateTimeOffset AdmittedAt,
    DateTimeOffset? DecidedAt,
    DateTimeOffset? CompletedAt,
    long ProgressVersion);
