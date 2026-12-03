namespace SmartParking.OperationService.Application.Incidents.DTOs;

public sealed record SlotOverrideAuditDto(
    Guid Id,
    Guid TenantId,
    Guid SiteId,
    Guid? IncidentId,
    Guid? ReservationId,
    Guid? SessionId,
    Guid SlotId,
    Guid? PreviousSlotId,
    Guid ActorUserId,
    string ApprovedCondition,
    string Reason,
    string PreviousState,
    string ResultingEffect,
    string OverrideStatus,
    DateTimeOffset CreatedAt,
    bool IsReplayed);
