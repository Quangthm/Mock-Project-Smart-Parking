namespace SmartParking.OperationService.Application.Incidents.DTOs;

public sealed record ReportSuspectedViolationRequest(
    Guid? IncidentId,
    Guid? SessionId,
    Guid? ReservationId,
    Guid ObservedSlotId,
    Guid? ExpectedSlotId,
    string ViolationCategory,
    DateTimeOffset? ObservationTime,
    bool EvidenceAvailable,
    decimal? LprConfidence,
    string? Notes);
