namespace SmartParking.OperationService.Domain.Incidents;

/// <summary>
/// Suspected-violation finding aggregate (FR-INC-03, FR-INC-04, BR-VIOL-02, BR-VIOL-03):
/// SUSPECTED -> IN_REVIEW -> CONFIRMED | DISMISSED.
/// </summary>
public sealed class ViolationFinding
{
    private ViolationFinding() { }

    public Guid Id { get; private set; }
    public Guid TenantId { get; private set; }
    public Guid SiteId { get; private set; }
    public Guid? IncidentId { get; private set; }
    public Guid? SessionId { get; private set; }
    public Guid? ReservationId { get; private set; }
    public Guid ObservedSlotId { get; private set; }
    public Guid? ExpectedSlotId { get; private set; }
    public Guid? ActualAllocationId { get; private set; }
    public string ViolationCategory { get; private set; } = string.Empty;
    public string Status { get; private set; } = ViolationStatus.Suspected;
    public DateTimeOffset ObservationTime { get; private set; }
    public DateTimeOffset ReceiptTime { get; private set; }
    public bool EvidenceAvailable { get; private set; }
    public decimal? LprConfidence { get; private set; }
    public string? Notes { get; private set; }
    public Guid ReportedBy { get; private set; }
    public Guid? ReviewedBy { get; private set; }
    public DateTimeOffset? ReviewedAt { get; private set; }
    public string? DecisionReason { get; private set; }
    public string PermittedConsequence { get; private set; } = PermittedViolationConsequence.None;
    public string? PublishedObligationRef { get; private set; }
    public string AllocationHistorySnapshot { get; private set; } = "[]";
    public string? IdempotencyKey { get; private set; }
    public int Version { get; private set; } = 1;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public static ViolationFinding ReportSuspected(
        Guid tenantId,
        Guid siteId,
        Guid actorUserId,
        Guid? incidentId,
        Guid? sessionId,
        Guid? reservationId,
        Guid observedSlotId,
        Guid? expectedSlotId,
        Guid? actualAllocationId,
        bool observedSlotMatchesAcceptedReallocation,
        string violationCategory,
        DateTimeOffset observationTime,
        DateTimeOffset receiptTime,
        bool evidenceAvailable,
        decimal? lprConfidence,
        string? notes,
        string allocationHistorySnapshotJson,
        string? idempotencyKey)
    {
        if (tenantId == Guid.Empty || siteId == Guid.Empty || actorUserId == Guid.Empty || observedSlotId == Guid.Empty)
            throw new IncidentDomainException(400, "INVALID_VIOLATION_SCOPE", "Tenant, site, actor, and observed slot identifiers are required.");

        var normalizedCategory = violationCategory?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!Domain.Incidents.ViolationCategory.IsValid(normalizedCategory))
            throw new IncidentDomainException(400, "INVALID_VIOLATION_CATEGORY", "Violation category is unsupported.");

        if (normalizedCategory == Domain.Incidents.ViolationCategory.WrongSlotParking && observedSlotMatchesAcceptedReallocation)
            throw new IncidentDomainException(422, "REALLOCATION_NOT_VIOLATION",
                "An accepted alternate allocation is not wrong-slot misconduct.");

        if (lprConfidence is < 0m or > 1m)
            throw new IncidentDomainException(400, "INVALID_LPR_CONFIDENCE", "LPR confidence must be between 0 and 1.");

        if (observationTime > receiptTime.AddMinutes(5))
            throw new IncidentDomainException(400, "INVALID_OBSERVATION_TIME", "Observation time cannot be materially ahead of receipt time.");

        return new ViolationFinding
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            SiteId = siteId,
            IncidentId = incidentId,
            SessionId = sessionId,
            ReservationId = reservationId,
            ObservedSlotId = observedSlotId,
            ExpectedSlotId = expectedSlotId,
            ActualAllocationId = actualAllocationId,
            ViolationCategory = normalizedCategory,
            Status = ViolationStatus.Suspected,
            ObservationTime = observationTime,
            ReceiptTime = receiptTime,
            EvidenceAvailable = evidenceAvailable,
            LprConfidence = lprConfidence,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            ReportedBy = actorUserId,
            PermittedConsequence = PermittedViolationConsequence.None,
            AllocationHistorySnapshot = string.IsNullOrWhiteSpace(allocationHistorySnapshotJson) ? "[]" : allocationHistorySnapshotJson,
            IdempotencyKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim(),
            Version = 1,
            CreatedAt = receiptTime,
            UpdatedAt = receiptTime
        };
    }

    public void Review(
        string targetStatus,
        Guid reviewerUserId,
        int? expectedVersion,
        string? reason,
        string? permittedConsequence,
        string? publishedObligationRef,
        bool? evidenceAvailable,
        DateTimeOffset reviewedAt)
    {
        if (reviewerUserId == Guid.Empty)
            throw new IncidentDomainException(400, "INVALID_ACTOR", "Reviewer identifier is required.");

        if (expectedVersion.HasValue && expectedVersion.Value != Version)
            throw new IncidentDomainException(409, "RESOURCE_VERSION_CONFLICT", "The violation finding changed; reload and retry.");

        var normalizedTarget = targetStatus?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!ViolationStatus.IsValid(normalizedTarget))
            throw new IncidentDomainException(400, "INVALID_VIOLATION_STATUS", "Target violation status is invalid.");

        var allowed = (Status, normalizedTarget) switch
        {
            (ViolationStatus.Suspected, ViolationStatus.InReview) => true,
            (ViolationStatus.InReview, ViolationStatus.Confirmed) => true,
            (ViolationStatus.InReview, ViolationStatus.Dismissed) => true,
            _ => false
        };

        if (!allowed)
            throw new IncidentDomainException(409, "INVALID_VIOLATION_TRANSITION",
                $"Violation finding cannot transition from {Status} to {normalizedTarget}.");

        if (evidenceAvailable.HasValue)
            EvidenceAvailable = evidenceAvailable.Value;

        if (normalizedTarget is ViolationStatus.Confirmed or ViolationStatus.Dismissed && string.IsNullOrWhiteSpace(reason))
            throw new IncidentDomainException(400, "REVIEW_REASON_REQUIRED",
                "A documented human review reason is required to confirm or dismiss a finding.");

        var normalizedConsequence = string.IsNullOrWhiteSpace(permittedConsequence)
            ? PermittedViolationConsequence.None
            : permittedConsequence.Trim().ToUpperInvariant();

        if (!PermittedViolationConsequence.IsValid(normalizedConsequence))
            throw new IncidentDomainException(400, "UNSUPPORTED_CONSEQUENCE",
                "Only assistance, documented correction, or approved published obligations are permitted.");

        if (normalizedTarget == ViolationStatus.Confirmed)
        {
            if (!EvidenceAvailable)
                throw new IncidentDomainException(422, "EVIDENCE_REQUIRED_FOR_CONFIRMATION",
                    "Missing evidence cannot be confirmed as a violation; keep under review or dismiss.");

            if (normalizedConsequence == PermittedViolationConsequence.PublishedObligationApplied &&
                string.IsNullOrWhiteSpace(publishedObligationRef))
                throw new IncidentDomainException(400, "PUBLISHED_OBLIGATION_REF_REQUIRED",
                    "Applying a published obligation requires an approved published obligation reference.");
        }
        else if (normalizedTarget == ViolationStatus.Dismissed &&
                 normalizedConsequence != PermittedViolationConsequence.None)
        {
            throw new IncidentDomainException(400, "INVALID_DISMISSAL_CONSEQUENCE",
                "A dismissed finding must carry NONE as permitted consequence.");
        }

        Status = normalizedTarget;
        ReviewedBy = reviewerUserId;
        ReviewedAt = reviewedAt;
        DecisionReason = string.IsNullOrWhiteSpace(reason) ? DecisionReason : reason.Trim();
        PermittedConsequence = normalizedTarget == ViolationStatus.InReview
            ? PermittedViolationConsequence.None
            : normalizedConsequence;
        PublishedObligationRef = normalizedTarget == ViolationStatus.Confirmed && !string.IsNullOrWhiteSpace(publishedObligationRef)
            ? publishedObligationRef.Trim()
            : null;
        Version += 1;
        UpdatedAt = reviewedAt;
    }
}
