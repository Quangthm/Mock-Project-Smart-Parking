namespace SmartParking.OperationService.Domain.PassPlans;

public sealed class PassSubscriptionRequest
{
    private PassSubscriptionRequest() { }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public Guid AccountId { get; private set; }
    public Guid IdempotencyKey { get; private set; }
    public string Fingerprint { get; private set; } = string.Empty;
    public Guid TenantId { get; private set; }
    public Guid SiteId { get; private set; }
    public Guid VehicleId { get; private set; }
    public string LicensePlate { get; private set; } = string.Empty;
    public string VehicleType { get; private set; } = string.Empty;
    public Guid PlanId { get; private set; }
    public int PlanRevision { get; private set; }
    public Guid FinancialTermId { get; private set; }
    public int FinancialTermRevision { get; private set; }
    public decimal Amount { get; private set; }
    public bool DemoPurchase { get; private set; }
    public string Currency { get; private set; } = "VND";
    public int PaymentHoldMinutes { get; private set; }
    public string PlanSnapshotJson { get; private set; } = "{}";
    public string FinancialSnapshotJson { get; private set; } = "{}";
    public string State { get; private set; } = "PENDING_AUTHORIZATION";
    public string? Code { get; private set; }
    public DateTimeOffset AdmittedAt { get; private set; }
    public DateTimeOffset OverallDeadline { get; private set; }
    public Guid AttemptId { get; private set; }
    public int AttemptNumber { get; private set; }
    public DateTimeOffset AttemptDeadline { get; private set; }
    public DateTimeOffset NextActionAt { get; private set; }
    public Guid? DecisionId { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }
    public bool AwaitingReply { get; private set; }
    public Guid? PaymentOrderId { get; private set; }
    public DateTimeOffset? PaymentOrderExpiresAt { get; private set; }
    public Guid? PaymentEventId { get; private set; }
    public Guid? PaymentTransactionId { get; private set; }
    public DateTimeOffset? ActiveAt { get; private set; }
    public DateTimeOffset? ExpireAt { get; private set; }

    public static PassSubscriptionRequest Admit(Guid requestId, Guid userId, Guid accountId, Guid idempotencyKey,
        string fingerprint, Guid tenantId, Guid siteId, Guid vehicleId, string licensePlate,
        string vehicleType, Guid planId, int planRevision, Guid financialTermId,
        int financialTermRevision, decimal amount, string currency, int paymentHoldMinutes,
        string planSnapshotJson, string financialSnapshotJson, DateTimeOffset now, bool demoPurchase = false)
    {
        if (requestId == Guid.Empty || userId == Guid.Empty || accountId == Guid.Empty || idempotencyKey == Guid.Empty ||
            tenantId == Guid.Empty || siteId == Guid.Empty || vehicleId == Guid.Empty ||
            planId == Guid.Empty || financialTermId == Guid.Empty || string.IsNullOrWhiteSpace(fingerprint) ||
            string.IsNullOrWhiteSpace(licensePlate) || amount <= 0 || currency != "VND" || paymentHoldMinutes <= 0)
            throw new ArgumentException("Pass purchase admission requires complete validated terms.");

        var request = new PassSubscriptionRequest
        {
            Id = requestId, UserId = userId, AccountId = accountId,
            IdempotencyKey = idempotencyKey, Fingerprint = fingerprint,
            TenantId = tenantId, SiteId = siteId, VehicleId = vehicleId,
            LicensePlate = licensePlate, VehicleType = vehicleType,
            PlanId = planId, PlanRevision = planRevision, FinancialTermId = financialTermId,
            FinancialTermRevision = financialTermRevision, Amount = amount, Currency = currency,
            PaymentHoldMinutes = paymentHoldMinutes, PlanSnapshotJson = planSnapshotJson,
            FinancialSnapshotJson = financialSnapshotJson, DemoPurchase = demoPurchase, AdmittedAt = now,
            OverallDeadline = now.AddSeconds(90)
        };
        request.StartAttempt(now);
        return request;
    }

    public bool Advance(DateTimeOffset now)
    {
        if (State != "PENDING_AUTHORIZATION" || now < NextActionAt) return false;
        if (now >= OverallDeadline)
        {
            State = "FAILED_DEPENDENCY";
            Code = "AUTHORIZATION_UNAVAILABLE";
            AwaitingReply = false;
            return false;
        }
        if (AwaitingReply)
        {
            AwaitingReply = false;
            if (AttemptNumber >= 3)
            {
                State = "FAILED_DEPENDENCY";
                Code = "AUTHORIZATION_UNAVAILABLE";
            }
            else NextActionAt = now.AddSeconds(AttemptNumber == 1 ? 10 : 30);
            return false;
        }
        StartAttempt(now);
        return true;
    }

    public bool AcceptDecision(Guid attemptId, int attemptNumber, Guid decisionId,
        DateTimeOffset decidedAt, bool allowed, DateTimeOffset receivedAt)
    {
        if (State != "PENDING_AUTHORIZATION" || !AwaitingReply || attemptId != AttemptId ||
            attemptNumber != AttemptNumber || decisionId == Guid.Empty || decidedAt < AdmittedAt ||
            decidedAt > receivedAt || decidedAt >= AttemptDeadline || receivedAt >= AttemptDeadline ||
            receivedAt >= OverallDeadline) return false;
        DecisionId = decisionId;
        DecidedAt = decidedAt;
        AwaitingReply = false;
        State = allowed ? "PENDING_ORDER" : "DENIED";
        NextActionAt = receivedAt;
        Code = allowed ? null : "CURRENT_ACCESS_DENIED";
        return true;
    }

    public void RecordPaymentOrder(Guid orderId, DateTimeOffset expiresAt)
    {
        if (State != "PENDING_ORDER" || orderId == Guid.Empty || expiresAt <= AdmittedAt ||
            PaymentOrderExpiresAt is not null && (expiresAt != PaymentOrderExpiresAt || PaymentOrderId != orderId))
            throw new InvalidOperationException("A monthly order can only be attached to an authorized request.");
        PaymentOrderId = orderId;
        PaymentOrderExpiresAt = expiresAt;
        State = "PENDING_PAYMENT";
        Code = null;
    }

    public bool Activate(Guid eventId, Guid transactionId, DateTimeOffset activatedAt,
        DateTimeOffset expiresAt, DateTimeOffset paidAt)
    {
        if (State != "PENDING_PAYMENT" || PaymentOrderId is null || PaymentOrderExpiresAt is null ||
            eventId == Guid.Empty || transactionId == Guid.Empty || paidAt >= PaymentOrderExpiresAt ||
            activatedAt >= PaymentOrderExpiresAt || expiresAt <= activatedAt)
            return false;
        PaymentEventId = eventId;
        PaymentTransactionId = transactionId;
        ActiveAt = activatedAt;
        ExpireAt = expiresAt;
        State = "ACTIVE";
        Code = null;
        return true;
    }

    public bool RecordLatePaymentReconciliation(Guid eventId, Guid transactionId, string code = "PAYMENT_AFTER_HOLD")
    {
        if (State is not ("PENDING_PAYMENT" or "EXPIRED") || eventId == Guid.Empty || transactionId == Guid.Empty ||
            string.IsNullOrWhiteSpace(code)) return false;
        PaymentEventId = eventId;
        PaymentTransactionId = transactionId;
        State = "REFUND_REQUESTED";
        Code = code;
        return true;
    }

    public bool ExpirePaymentOrder(DateTimeOffset now)
    {
        if (State != "PENDING_PAYMENT" || PaymentOrderExpiresAt is null || now < PaymentOrderExpiresAt) return false;
        State = "EXPIRED";
        Code = "PAYMENT_HOLD_EXPIRED";
        return true;
    }

    public void Defer(DateTimeOffset nextActionAt, string code)
    {
        if (State is "PENDING_ORDER" or "PENDING_AUTHORIZATION")
        {
            NextActionAt = nextActionAt;
            Code = code;
        }
    }

    public bool FailOrderIfExpired(DateTimeOffset now)
    {
        if (State != "PENDING_ORDER" || now < (PaymentOrderExpiresAt ?? OverallDeadline)) return false;
        State = "FAILED_DEPENDENCY";
        Code = "PAYMENT_ORDER_CREATION_EXPIRED";
        return true;
    }

    public void RecordOrderFailure(DateTimeOffset retryAt, string code)
    {
        if (State != "PENDING_ORDER") return;
        NextActionAt = retryAt;
        Code = code;
    }

    private void StartAttempt(DateTimeOffset now)
    {
        AttemptId = Guid.NewGuid();
        AttemptNumber++;
        AttemptDeadline = now.AddSeconds(5) < OverallDeadline ? now.AddSeconds(5) : OverallDeadline;
        NextActionAt = AttemptDeadline;
        AwaitingReply = true;
    }
}
