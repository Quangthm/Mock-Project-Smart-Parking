namespace SmartParking.OperationService.Application.Incidents.DTOs;

public sealed record ExecuteManualSlotOverrideRequest(
    Guid SlotId,
    string ApprovedCondition,
    string Reason,
    Guid? IncidentId,
    Guid? ReservationId,
    Guid? SessionId,
    string? TargetPhysicalVerifiedState);
