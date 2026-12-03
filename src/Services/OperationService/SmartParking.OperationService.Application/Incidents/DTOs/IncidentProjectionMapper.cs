using SmartParking.OperationService.Domain.Incidents;

namespace SmartParking.OperationService.Application.Incidents.DTOs;

internal static class IncidentProjectionMapper
{
    public static OperationalIncidentDto ToDto(
        OperationalIncident incident,
        IReadOnlyList<OperationalIncidentHistoryEntry> history,
        bool isReplayed = false) =>
        new(
            incident.Id,
            incident.TenantId,
            incident.SiteId,
            incident.IncidentType,
            incident.ReferenceId,
            incident.SlotId,
            incident.DeviceId,
            incident.SessionId,
            incident.ReservationId,
            incident.Description,
            incident.EvidenceAvailable,
            incident.EvidenceUrl,
            incident.ObservationTime,
            incident.ReceiptTime,
            incident.IsOfflineOutageReport,
            incident.ReportedBy,
            incident.AssignedTo,
            incident.AppealId,
            incident.Status,
            incident.ResolvedAt,
            incident.ResolutionNotes,
            incident.Version,
            incident.CreatedAt,
            incident.UpdatedAt,
            isReplayed,
            history.Select(ToHistoryDto).ToArray());

    public static OperationalIncidentHistoryDto ToHistoryDto(OperationalIncidentHistoryEntry entry) =>
        new(entry.Id, entry.FromStatus, entry.ToStatus, entry.ActorUserId,
            entry.Action, entry.Reason, entry.EvidenceAvailable, entry.OccurredAt);

    public static ViolationFindingDto ToDto(ViolationFinding finding, bool isReplayed = false) =>
        new(
            finding.Id,
            finding.TenantId,
            finding.SiteId,
            finding.IncidentId,
            finding.SessionId,
            finding.ReservationId,
            finding.ObservedSlotId,
            finding.ExpectedSlotId,
            finding.ActualAllocationId,
            finding.ViolationCategory,
            finding.Status,
            finding.ObservationTime,
            finding.ReceiptTime,
            finding.EvidenceAvailable,
            finding.LprConfidence,
            finding.Notes,
            finding.ReportedBy,
            finding.ReviewedBy,
            finding.ReviewedAt,
            finding.DecisionReason,
            finding.PermittedConsequence,
            finding.PublishedObligationRef,
            finding.AllocationHistorySnapshot,
            finding.Version,
            finding.CreatedAt,
            finding.UpdatedAt,
            isReplayed);

    public static SlotOverrideAuditDto ToDto(SlotOverrideAudit audit, bool isReplayed = false) =>
        new(
            audit.Id,
            audit.TenantId,
            audit.SiteId,
            audit.IncidentId,
            audit.ReservationId,
            audit.SessionId,
            audit.SlotId,
            audit.PreviousSlotId,
            audit.ActorUserId,
            audit.ApprovedCondition,
            audit.Reason,
            audit.PreviousState,
            audit.ResultingEffect,
            audit.OverrideStatus,
            audit.CreatedAt,
            isReplayed);

    public static ConflictRecoveryRecordDto ToDto(
        ConflictRecoveryRecord record,
        string resultingReservationStatus,
        bool isReplayed = false) =>
        new(
            record.Id,
            record.TenantId,
            record.SiteId,
            record.ReservationId,
            record.IncidentId,
            record.OriginalSlotId,
            record.CandidateSlotId,
            record.RecoveryAction,
            record.ActorUserId,
            record.Reason,
            record.PriorAllocationRevision,
            record.ResultingAllocationId,
            resultingReservationStatus,
            record.CreatedAt,
            isReplayed);
}
