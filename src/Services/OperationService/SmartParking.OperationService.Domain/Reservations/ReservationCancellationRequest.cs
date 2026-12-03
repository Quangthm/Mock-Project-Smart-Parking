namespace SmartParking.OperationService.Domain.Reservations;

/// <summary>
/// Durable Account-current REQUEST receipt for cancelling an own future reservation (UC-RES-03).
/// Separate from the reservation aggregate; no cancellation/release/refund occurs until Allowed.
/// </summary>
public sealed class ReservationCancellationRequest
{
    private ReservationCancellationRequest() { }

    public Guid Id { get; private set; }
    public Guid ReservationId { get; private set; }
    public Guid UserId { get; private set; }
    public Guid AccountId { get; private set; }
    public Guid IdempotencyKey { get; private set; }
    public string Operation { get; private set; } = "CANCEL_OWN_RESERVATION";
    public string RequestedMode { get; private set; } = "VOLUNTARY";
    public string Fingerprint { get; private set; } = "";
    public string State { get; private set; } = "CHECKING";
    public string AccountCheck { get; private set; } = "PENDING";
    public string? OutcomeCode { get; private set; }
    public string? ResolvedReason { get; private set; }
    public bool RefundRequested { get; private set; }
    public DateTimeOffset? RestrictedUntil { get; private set; }
    public DateTimeOffset AdmittedAt { get; private set; }
    public DateTimeOffset OverallDeadline { get; private set; }
    public Guid AttemptId { get; private set; }
    public Guid? DecisionId { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public long ProgressVersion { get; private set; } = 1;

    public void AdvanceProgressVersion() => ProgressVersion = checked(ProgressVersion + 1);

    public static ReservationCancellationRequest Admit(
        Guid reservationId,
        Guid userId,
        Guid accountId,
        Guid idempotencyKey,
        string requestedMode,
        string fingerprint,
        DateTimeOffset now,
        TimeSpan validity)
    {
        if (reservationId == Guid.Empty || userId == Guid.Empty || accountId == Guid.Empty ||
            idempotencyKey == Guid.Empty || string.IsNullOrWhiteSpace(fingerprint) ||
            requestedMode is not ("VOLUNTARY" or "FACILITY_FAILURE") ||
            validity <= TimeSpan.Zero)
            throw new ArgumentException("Cancellation admission requires valid identity, mode, fingerprint, and positive validity.");

        var utcNow = now.ToUniversalTime();
        return new ReservationCancellationRequest
        {
            Id = Guid.NewGuid(),
            ReservationId = reservationId,
            UserId = userId,
            AccountId = accountId,
            IdempotencyKey = idempotencyKey,
            Operation = "CANCEL_OWN_RESERVATION",
            RequestedMode = requestedMode,
            Fingerprint = fingerprint,
            State = "CHECKING",
            AccountCheck = "PENDING",
            AdmittedAt = utcNow,
            OverallDeadline = utcNow.Add(validity),
            AttemptId = Guid.NewGuid(),
            ProgressVersion = 1
        };
    }

    public bool AcceptAccountDecision(
        Guid attemptId,
        int attemptNumber,
        Guid decisionId,
        DateTimeOffset decidedAt,
        bool allowed,
        DateTimeOffset receivedAt)
    {
        if (State != "CHECKING" || AccountCheck != "PENDING" || attemptId != AttemptId ||
            attemptNumber != 1 || decisionId == Guid.Empty || decidedAt < AdmittedAt ||
            decidedAt > receivedAt || receivedAt >= OverallDeadline)
            return false;

        DecisionId = decisionId;
        DecidedAt = decidedAt.ToUniversalTime();
        AccountCheck = allowed ? "SUCCEEDED" : "REJECTED";
        if (allowed)
        {
            State = "FINALIZING";
        }
        else
        {
            State = "DENIED";
            OutcomeCode = "CURRENT_ACCESS_DENIED";
            CompletedAt = receivedAt.ToUniversalTime();
        }
        return true;
    }

    public void FailDependency(string code, DateTimeOffset at)
    {
        if (State is not ("CHECKING" or "FINALIZING")) return;
        if (AccountCheck == "PENDING") AccountCheck = "FAILED_DEPENDENCY";
        State = "FAILED_DEPENDENCY";
        OutcomeCode = code;
        CompletedAt = at.ToUniversalTime();
    }

    public void Expire(DateTimeOffset at)
    {
        if (State == "CHECKING")
            FailDependency("CANCELLATION_TIMED_OUT", at);
        else if (State == "FINALIZING")
            Reject("CANCELLATION_DEADLINE_EXPIRED", at);
    }

    public void CompleteCancelled(
        string resolvedReason,
        bool refundRequested,
        DateTimeOffset? restrictedUntil,
        DateTimeOffset completedAt)
    {
        if (State != "FINALIZING" || AccountCheck != "SUCCEEDED" || DecisionId is null)
            throw new InvalidOperationException("Account-current authorization is required before completing cancellation.");
        if (resolvedReason is not ("VOLUNTARY" or "FACILITY_FAILURE" or "ADMIN_CORRECTION"))
            throw new ArgumentException("Invalid cancellation reason.", nameof(resolvedReason));

        State = "CANCELLED";
        ResolvedReason = resolvedReason;
        RefundRequested = refundRequested;
        RestrictedUntil = restrictedUntil?.ToUniversalTime();
        OutcomeCode = null;
        CompletedAt = completedAt.ToUniversalTime();
    }

    public void Reject(string code, DateTimeOffset at)
    {
        if (State is not ("CHECKING" or "FINALIZING")) return;
        if (AccountCheck == "PENDING") AccountCheck = "SKIPPED";
        State = "REJECTED";
        OutcomeCode = code;
        CompletedAt = at.ToUniversalTime();
    }
}
