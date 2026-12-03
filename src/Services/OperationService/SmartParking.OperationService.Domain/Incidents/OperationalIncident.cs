namespace SmartParking.OperationService.Domain.Incidents;

/// <summary>
/// Operational incident lifecycle aggregate (FR-INC-01, FR-OPS-06):
/// REPORTED -> IN_REVIEW -> RESOLVED -> CLOSED.
/// </summary>
public sealed class OperationalIncident
{
    private OperationalIncident() { }

    public Guid Id { get; private set; }
    public Guid TenantId { get; private set; }
    public Guid SiteId { get; private set; }
    public string IncidentType { get; private set; } = string.Empty;
    public Guid? ReferenceId { get; private set; }
    public Guid? SlotId { get; private set; }
    public Guid? DeviceId { get; private set; }
    public Guid? SessionId { get; private set; }
    public Guid? ReservationId { get; private set; }
    public string? Description { get; private set; }
    public bool EvidenceAvailable { get; private set; }
    public string? EvidenceUrl { get; private set; }
    public DateTimeOffset ObservationTime { get; private set; }
    public DateTimeOffset ReceiptTime { get; private set; }
    public bool IsOfflineOutageReport { get; private set; }
    public Guid? ReportedBy { get; private set; }
    public Guid? AssignedTo { get; private set; }
    public Guid? AppealId { get; private set; }
    public string Status { get; private set; } = IncidentStatus.Reported;
    public DateTimeOffset? ResolvedAt { get; private set; }
    public string? ResolutionNotes { get; private set; }
    public string? IdempotencyKey { get; private set; }
    public int Version { get; private set; } = 1;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public static (OperationalIncident Incident, OperationalIncidentHistoryEntry InitialHistory) Report(
        Guid tenantId,
        Guid siteId,
        Guid actorUserId,
        string incidentType,
        Guid? slotId,
        Guid? deviceId,
        Guid? sessionId,
        Guid? reservationId,
        Guid? referenceId,
        DateTimeOffset observationTime,
        DateTimeOffset receiptTime,
        bool evidenceAvailable,
        string? evidenceUrl,
        bool isOfflineOutageReport,
        Guid? assignedTo,
        Guid? appealId,
        string? description,
        string? idempotencyKey)
    {
        if (tenantId == Guid.Empty || siteId == Guid.Empty || actorUserId == Guid.Empty)
            throw new IncidentDomainException(400, "INVALID_INCIDENT_SCOPE", "Tenant, site, and actor identifiers are required.");

        var normalizedType = incidentType?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!Domain.Incidents.IncidentType.IsValid(normalizedType))
            throw new IncidentDomainException(400, "INVALID_INCIDENT_TYPE", "Incident type is unsupported.");

        if (observationTime > receiptTime.AddMinutes(5))
            throw new IncidentDomainException(400, "INVALID_OBSERVATION_TIME", "Observation time cannot be materially ahead of receipt time.");

        if (string.IsNullOrWhiteSpace(description))
            throw new IncidentDomainException(400, "INVALID_INCIDENT_DESCRIPTION", "Incident description is required.");

        var normalizedEvidenceUrl = string.IsNullOrWhiteSpace(evidenceUrl) ? null : evidenceUrl.Trim();
        var effectiveEvidenceAvailable = evidenceAvailable || normalizedEvidenceUrl is not null;

        var id = Guid.NewGuid();
        var incident = new OperationalIncident
        {
            Id = id,
            TenantId = tenantId,
            SiteId = siteId,
            IncidentType = normalizedType,
            ReferenceId = referenceId ?? sessionId ?? reservationId,
            SlotId = slotId,
            DeviceId = deviceId,
            SessionId = sessionId,
            ReservationId = reservationId,
            Description = description.Trim(),
            EvidenceAvailable = effectiveEvidenceAvailable,
            EvidenceUrl = normalizedEvidenceUrl,
            ObservationTime = observationTime,
            ReceiptTime = receiptTime,
            IsOfflineOutageReport = isOfflineOutageReport,
            ReportedBy = actorUserId,
            AssignedTo = assignedTo ?? actorUserId,
            AppealId = appealId,
            Status = IncidentStatus.Reported,
            ResolvedAt = null,
            ResolutionNotes = null,
            IdempotencyKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim(),
            Version = 1,
            CreatedAt = receiptTime,
            UpdatedAt = receiptTime
        };

        var history = OperationalIncidentHistoryEntry.Record(
            id,
            tenantId,
            siteId,
            null,
            IncidentStatus.Reported,
            actorUserId,
            isOfflineOutageReport ? "INCIDENT_REPORTED_OFFLINE_OUTAGE" : "INCIDENT_REPORTED",
            incident.Description,
            effectiveEvidenceAvailable,
            receiptTime);

        return (incident, history);
    }

    public OperationalIncidentHistoryEntry Transition(
        string targetStatus,
        Guid actorUserId,
        int? expectedVersion,
        Guid? assignedTo,
        string? reason,
        bool? evidenceAvailable,
        string? evidenceUrl,
        string? resolutionNotes,
        Guid? appealId,
        DateTimeOffset occurredAt)
    {
        if (actorUserId == Guid.Empty)
            throw new IncidentDomainException(400, "INVALID_ACTOR", "Actor identifier is required.");

        if (expectedVersion.HasValue && expectedVersion.Value != Version)
            throw new IncidentDomainException(409, "RESOURCE_VERSION_CONFLICT", "The incident was modified by another actor; reload and retry.");

        var normalizedTarget = targetStatus?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!IncidentStatus.IsValid(normalizedTarget))
            throw new IncidentDomainException(400, "INVALID_INCIDENT_STATUS", "Target incident status is invalid.");

        var allowed = (Status, normalizedTarget) switch
        {
            (IncidentStatus.Reported, IncidentStatus.InReview) => true,
            (IncidentStatus.InReview, IncidentStatus.Resolved) => true,
            (IncidentStatus.Resolved, IncidentStatus.Closed) => true,
            _ => false
        };

        if (!allowed)
            throw new IncidentDomainException(409, "INVALID_INCIDENT_TRANSITION",
                $"Incident cannot transition from {Status} to {normalizedTarget}.");

        var effectiveNotes = string.IsNullOrWhiteSpace(resolutionNotes) ? reason : resolutionNotes;
        if (normalizedTarget is IncidentStatus.Resolved or IncidentStatus.Closed && string.IsNullOrWhiteSpace(effectiveNotes))
            throw new IncidentDomainException(400, "RESOLUTION_REASON_REQUIRED",
                "A documented reason or resolution note is required to resolve or close an incident.");

        var previous = Status;
        Status = normalizedTarget;
        if (assignedTo is { } handler && handler != Guid.Empty)
            AssignedTo = handler;
        if (appealId is { } linkedAppeal && linkedAppeal != Guid.Empty)
            AppealId = linkedAppeal;
        if (!string.IsNullOrWhiteSpace(evidenceUrl))
            EvidenceUrl = evidenceUrl.Trim();
        if (evidenceAvailable.HasValue)
            EvidenceAvailable = evidenceAvailable.Value || EvidenceUrl is not null;

        if (normalizedTarget == IncidentStatus.Resolved)
        {
            ResolvedAt = occurredAt;
            ResolutionNotes = effectiveNotes!.Trim();
        }
        else if (normalizedTarget == IncidentStatus.Closed && !string.IsNullOrWhiteSpace(effectiveNotes))
        {
            ResolutionNotes = effectiveNotes.Trim();
        }

        Version += 1;
        UpdatedAt = occurredAt;

        var action = normalizedTarget switch
        {
            IncidentStatus.InReview => "INCIDENT_STARTED_REVIEW",
            IncidentStatus.Resolved => "INCIDENT_RESOLVED",
            IncidentStatus.Closed => "INCIDENT_CLOSED",
            _ => "INCIDENT_UPDATED"
        };

        return OperationalIncidentHistoryEntry.Record(
            Id,
            TenantId,
            SiteId,
            previous,
            Status,
            actorUserId,
            action,
            effectiveNotes,
            EvidenceAvailable,
            occurredAt);
    }
}
