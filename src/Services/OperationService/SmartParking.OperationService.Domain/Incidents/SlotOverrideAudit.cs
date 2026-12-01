namespace SmartParking.OperationService.Domain.Incidents;

/// <summary>
/// Audited manual slot override record (FR-INC-06, BR-EMERG-01).
/// </summary>
public sealed class SlotOverrideAudit
{
    private SlotOverrideAudit() { }

    public Guid Id { get; private set; }
    public Guid TenantId { get; private set; }
    public Guid SiteId { get; private set; }
    public Guid? IncidentId { get; private set; }
    public Guid? ReservationId { get; private set; }
    public Guid? SessionId { get; private set; }
    public Guid SlotId { get; private set; }
    public Guid? PreviousSlotId { get; private set; }
    public Guid ActorUserId { get; private set; }
    public string ApprovedCondition { get; private set; } = string.Empty;
    public string Reason { get; private set; } = string.Empty;
    public string PreviousState { get; private set; } = string.Empty;
    public string ResultingEffect { get; private set; } = string.Empty;
    public string OverrideStatus { get; private set; } = "APPLIED";
    public string? IdempotencyKey { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public static SlotOverrideAudit Record(
        Guid tenantId,
        Guid siteId,
        Guid slotId,
        Guid? previousSlotId,
        Guid actorUserId,
        string approvedCondition,
        string reason,
        string previousState,
        string resultingEffect,
        Guid? incidentId,
        Guid? reservationId,
        Guid? sessionId,
        string? idempotencyKey,
        DateTimeOffset createdAt)
    {
        if (tenantId == Guid.Empty || siteId == Guid.Empty || slotId == Guid.Empty || actorUserId == Guid.Empty)
            throw new IncidentDomainException(400, "INVALID_OVERRIDE_SCOPE", "Tenant, site, slot, and actor identifiers are required.");

        var normalizedCondition = approvedCondition?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!SlotOverrideCondition.IsValid(normalizedCondition))
            throw new IncidentDomainException(400, "UNAPPROVED_OVERRIDE_CONDITION", "Manual slot override is only permitted under an approved operational condition.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new IncidentDomainException(400, "OVERRIDE_REASON_REQUIRED", "A documented reason is required for a manual slot override.");

        if (string.IsNullOrWhiteSpace(previousState) || string.IsNullOrWhiteSpace(resultingEffect))
            throw new IncidentDomainException(400, "OVERRIDE_AUDIT_INCOMPLETE", "Override audit requires both previous state and resulting effect.");

        return new SlotOverrideAudit
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            SiteId = siteId,
            IncidentId = incidentId,
            ReservationId = reservationId,
            SessionId = sessionId,
            SlotId = slotId,
            PreviousSlotId = previousSlotId,
            ActorUserId = actorUserId,
            ApprovedCondition = normalizedCondition,
            Reason = reason.Trim(),
            PreviousState = previousState.Trim(),
            ResultingEffect = resultingEffect.Trim(),
            OverrideStatus = "APPLIED",
            IdempotencyKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim(),
            CreatedAt = createdAt
        };
    }
}
