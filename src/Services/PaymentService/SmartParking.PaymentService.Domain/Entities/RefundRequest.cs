namespace SmartParking.PaymentService.Domain.Entities;

public class RefundRequest
{
    public const string StatusRequested = "REFUND_REQUESTED";
    public const string StatusApproved = "REFUND_APPROVED";
    public const string StatusSubmitted = "REFUND_SUBMITTED";
    public const string StatusCompleted = "REFUND_COMPLETED";
    public const string StatusRejected = "REJECTED";

    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid PaymentOrderId { get; set; }
    public Guid? CollectionId { get; init; }
    public Guid? SourceCollectionId { get; set; }
    public string? SourceReferenceType { get; set; }
    public Guid? SourceReferenceId { get; set; }
    public string? IdempotencyKey { get; set; }
    public string? RefundReasonCode { get; set; }
    public decimal Amount { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? EvidenceUrl { get; set; }
    public string Status { get; set; } = StatusRequested;
    public Guid? ApprovedBy { get; set; }
    public bool HandledByOwner { get; set; } = false;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public PaymentOrder? PaymentOrder { get; set; }

    public static RefundRequest ForVerifiedCollection(PaymentTransaction collection, string reason)
    {
        if (!collection.HasVerifiedProviderCollection())
            throw new InvalidOperationException("A collection disposition requires verified payment evidence.");

        return new RefundRequest
        {
            CollectionId = collection.Id,
            PaymentOrderId = collection.PaymentOrderId,
            TenantId = collection.TenantId,
            Amount = collection.Amount,
            Reason = reason
        };
    }

    public static RefundRequest ForAppealRefund(
        Guid tenantId,
        Guid paymentOrderId,
        Guid sourceCollectionId,
        Guid appealId,
        decimal amount,
        string reasonCode,
        string reason,
        string? evidenceUrl,
        string idempotencyKey,
        DateTimeOffset now)
    {
        if (tenantId == Guid.Empty) throw new ArgumentException("Tenant ID is required.", nameof(tenantId));
        if (paymentOrderId == Guid.Empty) throw new ArgumentException("Order ID is required.", nameof(paymentOrderId));
        if (sourceCollectionId == Guid.Empty) throw new ArgumentException("Collection ID is required.", nameof(sourceCollectionId));
        if (appealId == Guid.Empty) throw new ArgumentException("Appeal ID is required.", nameof(appealId));
        if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount));
        if (string.IsNullOrWhiteSpace(idempotencyKey)) throw new ArgumentException("Idempotency key is required.", nameof(idempotencyKey));

        return new RefundRequest
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PaymentOrderId = paymentOrderId,
            CollectionId = null,
            SourceCollectionId = sourceCollectionId,
            SourceReferenceType = "FINANCIAL_APPEAL",
            SourceReferenceId = appealId,
            IdempotencyKey = idempotencyKey.Trim(),
            RefundReasonCode = string.IsNullOrWhiteSpace(reasonCode) ? null : reasonCode.Trim(),
            Amount = amount,
            Reason = string.IsNullOrWhiteSpace(reason) ? "Appeal refund authorized" : reason.Trim(),
            EvidenceUrl = string.IsNullOrWhiteSpace(evidenceUrl) ? null : evidenceUrl.Trim(),
            Status = StatusRequested,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    public void TransitionTo(string nextStatus, Guid actorId, bool handledByOwner, DateTimeOffset now)
    {
        var normalized = nextStatus.Trim().ToUpperInvariant();
        var allowed = (Status, normalized) switch
        {
            (StatusRequested, StatusApproved or StatusRejected) => true,
            (StatusApproved, StatusSubmitted or StatusRejected) => true,
            (StatusSubmitted, StatusCompleted or StatusRejected) => true,
            _ => false
        };
        if (!allowed)
            throw new InvalidOperationException($"Cannot transition refund from '{Status}' to '{normalized}'.");

        Status = normalized;
        if (actorId != Guid.Empty)
            ApprovedBy = actorId;
        HandledByOwner = HandledByOwner || handledByOwner;
        UpdatedAt = now;
    }
}
