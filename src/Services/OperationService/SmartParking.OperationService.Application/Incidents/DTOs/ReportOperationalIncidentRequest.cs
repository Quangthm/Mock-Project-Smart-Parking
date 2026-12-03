namespace SmartParking.OperationService.Application.Incidents.DTOs;

public sealed record ReportOperationalIncidentRequest(
    string IncidentType,
    Guid? SlotId,
    Guid? DeviceId,
    Guid? SessionId,
    Guid? ReservationId,
    Guid? ReferenceId,
    DateTimeOffset? ObservationTime,
    DateTimeOffset? ReceiptTime,
    bool EvidenceAvailable,
    string? EvidenceUrl,
    bool IsOfflineOutageReport,
    Guid? AssignedTo,
    Guid? AppealId,
    string Description);
