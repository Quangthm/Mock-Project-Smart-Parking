namespace SmartParking.OperationService.Domain.Entities;

public sealed class SessionFine
{
    public const string StatusIssued = "ISSUED";
    public const string StatusWaived = "WAIVED";
    public const string StatusAdjusted = "ADJUSTED";
    public const string StatusPaid = "PAID";

    private SessionFine() { }

    public Guid Id { get; private set; }
    public Guid TenantId { get; private set; }
    public Guid SiteId { get; private set; }
    public Guid SessionId { get; private set; }
    public Guid? AccountId { get; private set; }
    public string FineCode { get; private set; } = string.Empty;
    public string Reason { get; private set; } = string.Empty;
    public decimal OriginalAmount { get; private set; }
    public decimal AdjustedAmount { get; private set; }
    public string Status { get; private set; } = StatusIssued;
    public Guid IssuedBy { get; private set; }
    public DateTimeOffset IssuedAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public int Version { get; set; } = 1;

    public static SessionFine Issue(
        Guid id,
        Guid tenantId,
        Guid siteId,
        Guid sessionId,
        Guid? accountId,
        string fineCode,
        string reason,
        decimal amount,
        Guid issuedBy,
        DateTimeOffset issuedAt)
    {
        if (id == Guid.Empty) throw new ArgumentException("Fine ID is required.", nameof(id));
        if (tenantId == Guid.Empty) throw new ArgumentException("Tenant ID is required.", nameof(tenantId));
        if (siteId == Guid.Empty) throw new ArgumentException("Site ID is required.", nameof(siteId));
        if (sessionId == Guid.Empty) throw new ArgumentException("Session ID is required.", nameof(sessionId));
        if (issuedBy == Guid.Empty) throw new ArgumentException("Issuer ID is required.", nameof(issuedBy));
        if (string.IsNullOrWhiteSpace(fineCode) || fineCode.Trim().Length > 80)
            throw new ArgumentException("Fine code is required (max 80 chars).", nameof(fineCode));
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Fine reason is required.", nameof(reason));
        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Fine amount must be greater than zero.");

        return new SessionFine
        {
            Id = id,
            TenantId = tenantId,
            SiteId = siteId,
            SessionId = sessionId,
            AccountId = accountId,
            FineCode = fineCode.Trim().ToUpperInvariant(),
            Reason = reason.Trim(),
            OriginalAmount = amount,
            AdjustedAmount = amount,
            Status = StatusIssued,
            IssuedBy = issuedBy,
            IssuedAt = issuedAt,
            CreatedAt = issuedAt,
            UpdatedAt = issuedAt,
            Version = 1
        };
    }

    public bool IsOpenForAppealOrCheckout() => Status is StatusIssued or StatusAdjusted && AdjustedAmount > 0;

    public decimal ApplyPreCutoffAdjustment(decimal reductionAmount, DateTimeOffset now)
    {
        if (Status == StatusPaid || Status == StatusWaived)
            throw new InvalidOperationException("Cannot adjust a settled or already waived fine.");
        if (reductionAmount <= 0 || reductionAmount > AdjustedAmount)
            throw new ArgumentOutOfRangeException(nameof(reductionAmount), "Reduction must be positive and not exceed the remaining fine amount.");

        var remaining = AdjustedAmount - reductionAmount;
        AdjustedAmount = remaining;
        Status = remaining == 0 ? StatusWaived : StatusAdjusted;
        UpdatedAt = now;
        return reductionAmount;
    }

    public void MarkPaid(DateTimeOffset now)
    {
        if (Status == StatusWaived)
            return;
        Status = StatusPaid;
        UpdatedAt = now;
    }
}
