namespace SmartParking.OperationService.Application.Incidents.DTOs;

public sealed record TransitionOperationalIncidentRequest(
    string TargetStatus,
    int? ExpectedVersion,
    Guid? AssignedTo,
    string? Reason,
    bool? EvidenceAvailable,
    string? EvidenceUrl,
    string? ResolutionNotes,
    Guid? AppealId);
