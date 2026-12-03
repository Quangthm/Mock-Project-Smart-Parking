namespace SmartParking.OperationService.Application.Usecase.Appeals;

public sealed record SubmitFinancialAppealRequest(
    string TargetType,
    Guid TargetId,
    Guid? SessionFineId,
    string Reason,
    string? EvidenceUrl,
    decimal? RequestedAdjustmentAmount);
