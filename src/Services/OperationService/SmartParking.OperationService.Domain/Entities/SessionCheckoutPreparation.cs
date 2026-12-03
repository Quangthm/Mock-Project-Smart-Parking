namespace SmartParking.OperationService.Domain.Entities;

public sealed class SessionCheckoutPreparation
{
    private SessionCheckoutPreparation() { }

    public Guid Id { get; private set; }
    public Guid TenantId { get; private set; }
    public Guid SiteId { get; private set; }
    public Guid SessionId { get; private set; }
    public DateTimeOffset CutoffAt { get; private set; }
    public bool BaseFeeCovered { get; private set; }
    public decimal FrozenFineTotal { get; private set; }
    public string FrozenFineSnapshot { get; private set; } = "[]";
    public Guid? PaymentOrderId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public static SessionCheckoutPreparation Create(
        Guid id,
        Guid tenantId,
        Guid siteId,
        Guid sessionId,
        DateTimeOffset cutoffAt,
        bool baseFeeCovered,
        decimal frozenFineTotal,
        string frozenFineSnapshotJson)
    {
        if (id == Guid.Empty) throw new ArgumentException("Preparation ID is required.", nameof(id));
        if (tenantId == Guid.Empty) throw new ArgumentException("Tenant ID is required.", nameof(tenantId));
        if (siteId == Guid.Empty) throw new ArgumentException("Site ID is required.", nameof(siteId));
        if (sessionId == Guid.Empty) throw new ArgumentException("Session ID is required.", nameof(sessionId));
        if (frozenFineTotal < 0) throw new ArgumentOutOfRangeException(nameof(frozenFineTotal));

        return new SessionCheckoutPreparation
        {
            Id = id,
            TenantId = tenantId,
            SiteId = siteId,
            SessionId = sessionId,
            CutoffAt = cutoffAt,
            BaseFeeCovered = baseFeeCovered,
            FrozenFineTotal = frozenFineTotal,
            FrozenFineSnapshot = string.IsNullOrWhiteSpace(frozenFineSnapshotJson) ? "[]" : frozenFineSnapshotJson,
            CreatedAt = cutoffAt,
            UpdatedAt = cutoffAt
        };
    }

    public void BindPaymentOrder(Guid orderId, DateTimeOffset now)
    {
        if (orderId == Guid.Empty) throw new ArgumentException("Order ID is required.", nameof(orderId));
        if (PaymentOrderId.HasValue && PaymentOrderId.Value != orderId)
            throw new InvalidOperationException("Checkout preparation is already bound to a different payment order.");

        PaymentOrderId = orderId;
        UpdatedAt = now;
    }
}
