namespace SmartParking.OperationService.Application.Incidents.DTOs;

public sealed record RecoverReservationConflictRequest(
    string Action,
    Guid? CandidateSlotId,
    Guid? IncidentId,
    int? ExpectedVersion,
    string Reason);
