namespace SmartParking.OperationService.Domain.Incidents;

/// <summary>
/// Immutable append-only audit entry recording a state or handler transition for an operational incident.
/// </summary>
public sealed class OperationalIncidentHistoryEntry
{
    private OperationalIncidentHistoryEntry() { }

    public Guid Id { get; private set; }
    public Guid IncidentId { get; private set; }
    public Guid TenantId { get; private set; }
    public Guid SiteId { get; private set; }
    public string? FromStatus { get; private set; }
    public string ToStatus { get; private set; } = string.Empty;
    public Guid ActorUserId { get; private set; }
    public string Action { get; private set; } = string.Empty;
    public string? Reason { get; private set; }
    public bool EvidenceAvailable { get; private set; }
    public DateTimeOffset OccurredAt { get; private set; }

    public static OperationalIncidentHistoryEntry Record(
        Guid incidentId,
        Guid tenantId,
        Guid siteId,
        string? fromStatus,
        string toStatus,
        Guid actorUserId,
        string action,
        string? reason,
        bool evidenceAvailable,
        DateTimeOffset occurredAt)
    {
        if (incidentId == Guid.Empty || tenantId == Guid.Empty || siteId == Guid.Empty || actorUserId == Guid.Empty)
            throw new IncidentDomainException(400, "INVALID_INCIDENT_HISTORY", "Incident history requires valid scope and actor identifiers.");
        if (!IncidentStatus.IsValid(toStatus))
            throw new IncidentDomainException(400, "INVALID_INCIDENT_STATUS", "Target incident status is invalid.");
        if (string.IsNullOrWhiteSpace(action))
            throw new IncidentDomainException(400, "INVALID_INCIDENT_HISTORY", "History action is required.");

        return new OperationalIncidentHistoryEntry
        {
            Id = Guid.NewGuid(),
            IncidentId = incidentId,
            TenantId = tenantId,
            SiteId = siteId,
            FromStatus = fromStatus,
            ToStatus = toStatus,
            ActorUserId = actorUserId,
            Action = action.Trim(),
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
            EvidenceAvailable = evidenceAvailable,
            OccurredAt = occurredAt
        };
    }
}
