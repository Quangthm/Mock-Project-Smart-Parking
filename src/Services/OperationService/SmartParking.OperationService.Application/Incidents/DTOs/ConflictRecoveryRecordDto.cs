namespace SmartParking.OperationService.Application.Incidents.DTOs;

public sealed record ConflictRecoveryRecordDto(
    Guid Id,
    Guid TenantId,
    Guid SiteId,
    Guid ReservationId,
    Guid? IncidentId,
    Guid? OriginalSlotId,
    Guid? CandidateSlotId,
    string RecoveryAction,
    Guid ActorUserId,
    string Reason,
    int PriorAllocationRevision,
    Guid? ResultingAllocationId,
    string ResultingReservationStatus,
    DateTimeOffset CreatedAt,
    bool IsReplayed);
