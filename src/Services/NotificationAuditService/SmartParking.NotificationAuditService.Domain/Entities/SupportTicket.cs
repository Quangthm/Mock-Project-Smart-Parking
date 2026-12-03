namespace SmartParking.NotificationAuditService.Domain.Entities;

public class SupportTicket
{
    public const string StatusOpen = "OPEN";
    public const string StatusInProgress = "IN_PROGRESS";
    public const string StatusWaitingForCustomer = "WAITING_FOR_CUSTOMER";
    public const string StatusResolved = "RESOLVED";
    public const string StatusClosed = "CLOSED";

    public static readonly string[] SupportedCategories =
    [
        "GENERAL_INQUIRY",
        "PAYMENT_DISPUTE",
        "ACCOUNT_RECOVERY",
        "FACILITY_COMPLAINT",
        "SYSTEM_BUG"
    ];

    public static readonly string[] SupportedPriorities = ["LOW", "MEDIUM", "HIGH", "URGENT"];

    private SupportTicket() { }

    public Guid Id { get; private set; }
    public string TicketNumber { get; private set; } = string.Empty;
    public Guid? TenantId { get; private set; }
    public Guid? SiteId { get; private set; }
    public Guid RequesterId { get; private set; }
    public string Category { get; private set; } = "GENERAL_INQUIRY";
    public string Subject { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public string Priority { get; private set; } = "MEDIUM";
    public string Status { get; private set; } = StatusOpen;
    public Guid? AssignedTo { get; private set; }
    public string? ResolutionNotes { get; private set; }
    public DateTimeOffset? ResolvedAt { get; private set; }
    public string? IdempotencyKey { get; private set; }
    public string? IdempotencyPayloadHash { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public List<SupportTicketMessage> Messages { get; private set; } = new();

    public static SupportTicket Create(
        Guid id,
        string ticketNumber,
        Guid requesterId,
        string category,
        string subject,
        string description,
        string priority,
        Guid? siteId,
        Guid? tenantId,
        string? idempotencyKey,
        DateTimeOffset now,
        string? idempotencyPayloadHash = null)
    {
        if (id == Guid.Empty) throw new ArgumentException("Ticket ID is required.", nameof(id));
        if (requesterId == Guid.Empty) throw new ArgumentException("Requester ID is required.", nameof(requesterId));
        var normalizedCategory = category.Trim().ToUpperInvariant();
        if (!SupportedCategories.Contains(normalizedCategory))
            throw new ArgumentException($"Unsupported ticket category '{category}'.", nameof(category));
        var normalizedPriority = string.IsNullOrWhiteSpace(priority) ? "MEDIUM" : priority.Trim().ToUpperInvariant();
        if (!SupportedPriorities.Contains(normalizedPriority))
            throw new ArgumentException($"Unsupported ticket priority '{priority}'.", nameof(priority));
        if (string.IsNullOrWhiteSpace(subject))
            throw new ArgumentException("Subject is required.", nameof(subject));
        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Description is required.", nameof(description));

        return new SupportTicket
        {
            Id = id,
            TicketNumber = ticketNumber,
            TenantId = tenantId,
            SiteId = siteId,
            RequesterId = requesterId,
            Category = normalizedCategory,
            Subject = subject.Trim(),
            Description = description.Trim(),
            Priority = normalizedPriority,
            Status = StatusOpen,
            IdempotencyKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim(),
            IdempotencyPayloadHash = string.IsNullOrWhiteSpace(idempotencyPayloadHash) ? null : idempotencyPayloadHash.Trim(),
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    public void TransitionStatus(string nextStatus, Guid staffId, string? resolutionNotes, DateTimeOffset now)
    {
        var normalized = nextStatus.Trim().ToUpperInvariant();
        var allowed = (Status, normalized) switch
        {
            (StatusOpen, StatusInProgress or StatusWaitingForCustomer or StatusResolved or StatusClosed) => true,
            (StatusInProgress, StatusWaitingForCustomer or StatusResolved or StatusClosed) => true,
            (StatusWaitingForCustomer, StatusInProgress or StatusResolved or StatusClosed) => true,
            (StatusResolved, StatusClosed) => true,
            _ => false
        };
        if (!allowed)
            throw new InvalidOperationException($"Cannot transition support ticket from '{Status}' to '{normalized}'.");

        if (staffId != Guid.Empty && AssignedTo is null)
            AssignedTo = staffId;

        Status = normalized;
        if (!string.IsNullOrWhiteSpace(resolutionNotes))
            ResolutionNotes = resolutionNotes.Trim();
        if (normalized is StatusResolved or StatusClosed && ResolvedAt is null)
            ResolvedAt = now;
        UpdatedAt = now;
    }

    public void Touch(DateTimeOffset now) => UpdatedAt = now;
}
