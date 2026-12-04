namespace SmartParking.OperationService.Domain.Incidents;

/// <summary>
/// Audited reservation-conflict recovery record (FR-RES-09, UC-RES-02).
/// </summary>
public sealed class ConflictRecoveryRecord
{
    private ConflictRecoveryRecord() { }

    public Guid Id { get; private set; }
    public Guid TenantId { get; private set; }
    public Guid SiteId { get; private set; }
    public Guid ReservationId { get; private set; }
    public Guid? IncidentId { get; private set; }
    public Guid? OriginalSlotId { get; private set; }
    public Guid? CandidateSlotId { get; private set; }
    public string RecoveryAction { get; private set; } = string.Empty;
    public Guid ActorUserId { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    public int PriorAllocationRevision { get; private set; }
    public Guid? ResultingAllocationId { get; private set; }
    public string? IdempotencyKey { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public static ConflictRecoveryRecord Create(
        Guid tenantId,
        Guid siteId,
        Guid reservationId,
        Guid? incidentId,
        Guid? originalSlotId,
        Guid? candidateSlotId,
        string recoveryAction,
        Guid actorUserId,
        string reason,
        int priorAllocationRevision,
        Guid? resultingAllocationId,
        string? idempotencyKey,
        DateTimeOffset createdAt)
    {
        if (tenantId == Guid.Empty || siteId == Guid.Empty || reservationId == Guid.Empty || actorUserId == Guid.Empty)
            throw new IncidentDomainException(400, "INVALID_RECOVERY_SCOPE", "Tenant, site, reservation, and actor identifiers are required.");

        var normalizedAction = recoveryAction?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!ConflictRecoveryAction.IsValid(normalizedAction))
            throw new IncidentDomainException(400, "INVALID_RECOVERY_ACTION", "Conflict recovery action is invalid.");

        if (normalizedAction == ConflictRecoveryAction.AssignAlternative && (!candidateSlotId.HasValue || candidateSlotId.Value == Guid.Empty))
            throw new IncidentDomainException(400, "CANDIDATE_SLOT_REQUIRED", "Assigning an alternative requires a compatible candidate slot.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new IncidentDomainException(400, "RECOVERY_REASON_REQUIRED", "A documented reason is required for conflict recovery.");

        return new ConflictRecoveryRecord
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            SiteId = siteId,
            ReservationId = reservationId,
            IncidentId = incidentId,
            OriginalSlotId = originalSlotId,
            CandidateSlotId = candidateSlotId,
            RecoveryAction = normalizedAction,
            ActorUserId = actorUserId,
            Reason = reason.Trim(),
            PriorAllocationRevision = priorAllocationRevision,
            ResultingAllocationId = resultingAllocationId,
            IdempotencyKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim(),
            CreatedAt = createdAt
        };
    }
}
