namespace SmartParking.OperationService.Application.Incidents.DTOs;

public sealed record OperationalIncidentHistoryDto(
    Guid Id,
    string? FromStatus,
    string ToStatus,
    Guid ActorUserId,
    string Action,
    string? Reason,
    bool EvidenceAvailable,
    DateTimeOffset OccurredAt);
