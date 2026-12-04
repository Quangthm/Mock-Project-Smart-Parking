namespace SmartParking.OperationService.Domain.Entities;

public sealed class FinancialAppeal
{
    public const string StatusSubmitted = "SUBMITTED";
    public const string StatusInReview = "IN_REVIEW";
    public const string StatusAccepted = "ACCEPTED";
    public const string StatusRejected = "REJECTED";

    public const string TargetPaidParkingFee = "PAID_PARKING_FEE";
    public const string TargetPaidCheckoutFine = "PAID_CHECKOUT_FINE";
    public const string TargetIssuedUnpaidFine = "ISSUED_UNPAID_FINE";

    public const string ResolutionPreCutoffWaiver = "PRE_CUTOFF_WAIVER";
    public const string ResolutionPostCutoffAdjustment = "POST_CUTOFF_ADJUSTMENT";
    public const string ResolutionSettledRefundRequested = "SETTLED_REFUND_REQUESTED";
    public const string ResolutionNone = "NONE";

    private FinancialAppeal() { }

    public Guid Id { get; private set; }
    public string AppealNumber { get; private set; } = string.Empty;
    public Guid TenantId { get; private set; }
    public Guid SiteId { get; private set; }
    public Guid DriverAccountId { get; private set; }
    public string TargetType { get; private set; } = string.Empty;
    public Guid TargetId { get; private set; }
    public Guid? SessionId { get; private set; }
    public Guid? SessionFineId { get; private set; }
    public Guid? PaymentOrderId { get; private set; }
    public Guid? PaymentCollectionId { get; private set; }
    public string? IdempotencyKey { get; private set; }
    public string? IdempotencyPayloadHash { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    public string? EvidenceUrl { get; private set; }
    public decimal? RequestedAdjustmentAmount { get; private set; }
    public decimal? ApprovedAdjustmentAmount { get; private set; }
    public string Status { get; private set; } = StatusSubmitted;
    public string? ResolutionMode { get; private set; }
    public decimal PreCutoffWaivedAmount { get; private set; }
    public decimal OutstandingAdjustmentAmount { get; private set; }
    public Guid? RefundRequestId { get; private set; }
    public string? RefundStatusSnapshot { get; private set; }
    public Guid? AssignedOperatorId { get; private set; }
    public bool EscalatedToOwner { get; private set; }
    public string? DecisionNote { get; private set; }
    public Guid? DecidedBy { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public int Version { get; set; } = 1;

    public static FinancialAppeal Submit(
        Guid id,
        string appealNumber,
        Guid tenantId,
        Guid siteId,
        Guid driverAccountId,
        string targetType,
        Guid targetId,
        Guid? sessionId,
        Guid? sessionFineId,
        Guid? paymentOrderId,
        Guid? paymentCollectionId,
        string? idempotencyKey,
        string? idempotencyPayloadHash,
        string reason,
        string? evidenceUrl,
        decimal? requestedAdjustmentAmount,
        DateTimeOffset now)
    {
        if (id == Guid.Empty) throw new ArgumentException("Appeal ID is required.", nameof(id));
        if (tenantId == Guid.Empty) throw new ArgumentException("Tenant ID is required.", nameof(tenantId));
        if (siteId == Guid.Empty) throw new ArgumentException("Site ID is required.", nameof(siteId));
        if (driverAccountId == Guid.Empty) throw new ArgumentException("Driver account ID is required.", nameof(driverAccountId));
        if (targetId == Guid.Empty) throw new ArgumentException("Target ID is required.", nameof(targetId));
        if (targetType is not (TargetPaidParkingFee or TargetPaidCheckoutFine or TargetIssuedUnpaidFine))
            throw new ArgumentException("Unsupported financial appeal target type.", nameof(targetType));
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 10)
            throw new ArgumentException("Appeal reason must be at least 10 characters.", nameof(reason));
        if (requestedAdjustmentAmount is <= 0)
            throw new ArgumentOutOfRangeException(nameof(requestedAdjustmentAmount), "Requested adjustment must be positive.");

        return new FinancialAppeal
        {
            Id = id,
            AppealNumber = appealNumber,
            TenantId = tenantId,
            SiteId = siteId,
            DriverAccountId = driverAccountId,
            TargetType = targetType,
            TargetId = targetId,
            SessionId = sessionId,
            SessionFineId = sessionFineId,
            PaymentOrderId = paymentOrderId,
            PaymentCollectionId = paymentCollectionId,
            IdempotencyKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim(),
            IdempotencyPayloadHash = idempotencyPayloadHash,
            Reason = reason.Trim(),
            EvidenceUrl = string.IsNullOrWhiteSpace(evidenceUrl) ? null : evidenceUrl.Trim(),
            RequestedAdjustmentAmount = requestedAdjustmentAmount,
            Status = StatusSubmitted,
            CreatedAt = now,
            UpdatedAt = now,
            Version = 1
        };
    }

    public void StartReview(Guid operatorOrOwnerId, DateTimeOffset now)
    {
        if (Status != StatusSubmitted)
            throw new InvalidOperationException($"Cannot start review from state '{Status}'.");
        AssignedOperatorId ??= operatorOrOwnerId;
        Status = StatusInReview;
        UpdatedAt = now;
    }

    public void EscalateToOwner(DateTimeOffset now)
    {
        if (Status is not (StatusSubmitted or StatusInReview))
            throw new InvalidOperationException($"Cannot escalate an appeal in terminal state '{Status}'.");
        EscalatedToOwner = true;
        if (Status == StatusSubmitted)
            Status = StatusInReview;
        UpdatedAt = now;
    }

    public void Accept(
        Guid decidedBy,
        decimal approvedAdjustmentAmount,
        string resolutionMode,
        string decisionNote,
        DateTimeOffset now,
        decimal preCutoffWaivedAmount = 0m,
        decimal outstandingAdjustmentAmount = 0m,
        Guid? refundRequestId = null,
        string? refundStatusSnapshot = null)
    {
        if (Status is not (StatusSubmitted or StatusInReview))
            throw new InvalidOperationException($"Cannot decide an appeal from state '{Status}'.");
        if (approvedAdjustmentAmount <= 0)
            throw new ArgumentOutOfRangeException(nameof(approvedAdjustmentAmount), "Approved adjustment amount must be positive.");
        if (resolutionMode is not (ResolutionPreCutoffWaiver or ResolutionPostCutoffAdjustment or ResolutionSettledRefundRequested))
            throw new ArgumentException("Invalid resolution mode for acceptance.", nameof(resolutionMode));

        Status = StatusAccepted;
        ApprovedAdjustmentAmount = approvedAdjustmentAmount;
        ResolutionMode = resolutionMode;
        PreCutoffWaivedAmount = preCutoffWaivedAmount;
        OutstandingAdjustmentAmount = outstandingAdjustmentAmount;
        RefundRequestId = refundRequestId;
        RefundStatusSnapshot = refundStatusSnapshot;
        DecisionNote = string.IsNullOrWhiteSpace(decisionNote) ? "Approved." : decisionNote.Trim();
        DecidedBy = decidedBy;
        DecidedAt = now;
        UpdatedAt = now;
    }

    public void Reject(Guid decidedBy, string decisionNote, DateTimeOffset now)
    {
        if (Status is not (StatusSubmitted or StatusInReview))
            throw new InvalidOperationException($"Cannot reject an appeal from state '{Status}'.");
        if (string.IsNullOrWhiteSpace(decisionNote))
            throw new ArgumentException("Rejection reason is required.", nameof(decisionNote));

        Status = StatusRejected;
        ApprovedAdjustmentAmount = 0m;
        ResolutionMode = ResolutionNone;
        DecisionNote = decisionNote.Trim();
        DecidedBy = decidedBy;
        DecidedAt = now;
        UpdatedAt = now;
    }

    public void AttachRefundOutcome(Guid refundRequestId, string refundStatusSnapshot, DateTimeOffset now)
    {
        if (Status != StatusAccepted)
            throw new InvalidOperationException("Cannot attach refund outcome unless appeal is accepted.");
        if (refundRequestId == Guid.Empty || (RefundRequestId.HasValue && RefundRequestId != refundRequestId))
            throw new InvalidOperationException("Refund identity conflicts with the accepted appeal.");
        var progress = RefundProgress(refundStatusSnapshot);
        if (progress == 0)
            throw new InvalidOperationException("Unknown refund status.");
        if (progress <= RefundProgress(RefundStatusSnapshot)) return;
        RefundRequestId = refundRequestId;
        RefundStatusSnapshot = refundStatusSnapshot;
        if (ResolutionMode == ResolutionPostCutoffAdjustment &&
            refundStatusSnapshot is "REFUND_REQUESTED" or "REFUND_APPROVED" or "REFUND_SUBMITTED" or "REFUND_COMPLETED")
        {
            OutstandingAdjustmentAmount = 0m;
            ResolutionMode = ResolutionSettledRefundRequested;
        }
        if (now > UpdatedAt) UpdatedAt = now;
    }

    private static int RefundProgress(string? status) => status switch
    {
        "REFUND_REQUESTED" => 1,
        "REFUND_APPROVED" => 2,
        "REFUND_SUBMITTED" => 3,
        "REFUND_COMPLETED" or "REJECTED" => 4,
        _ => 0
    };

    public void BindSettledCollection(Guid orderId, Guid collectionId, DateTimeOffset now)
    {
        if (orderId == Guid.Empty || collectionId == Guid.Empty ||
            (PaymentOrderId.HasValue && PaymentOrderId != orderId) ||
            (PaymentCollectionId.HasValue && PaymentCollectionId != collectionId))
            throw new InvalidOperationException("Settled collection conflicts with the appeal binding.");
        LinkPaymentOrder(orderId, now);
        PaymentCollectionId = collectionId;
    }

    public void LinkPaymentOrder(Guid paymentOrderId, DateTimeOffset now)
    {
        if (paymentOrderId == Guid.Empty)
            return;
        if (!PaymentOrderId.HasValue)
        {
            PaymentOrderId = paymentOrderId;
            if (now > UpdatedAt) UpdatedAt = now;
        }
    }

    public void MarkPostCutoffAppliedPreCutoff(decimal waivedAmount, DateTimeOffset now)
    {
        if (waivedAmount <= 0 || OutstandingAdjustmentAmount <= 0)
            return;

        var applied = Math.Min(waivedAmount, OutstandingAdjustmentAmount);
        OutstandingAdjustmentAmount = Math.Max(0m, OutstandingAdjustmentAmount - applied);
        PreCutoffWaivedAmount += applied;
        if (OutstandingAdjustmentAmount == 0m)
            ResolutionMode = ResolutionPreCutoffWaiver;
        UpdatedAt = now;
    }
}
