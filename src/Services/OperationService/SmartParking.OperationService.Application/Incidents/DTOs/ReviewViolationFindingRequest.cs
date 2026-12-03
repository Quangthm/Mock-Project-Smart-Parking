namespace SmartParking.OperationService.Application.Incidents.DTOs;

public sealed record ReviewViolationFindingRequest(
    string TargetStatus,
    int? ExpectedVersion,
    string? Reason,
    string? PermittedConsequence,
    string? PublishedObligationRef,
    bool? EvidenceAvailable);
