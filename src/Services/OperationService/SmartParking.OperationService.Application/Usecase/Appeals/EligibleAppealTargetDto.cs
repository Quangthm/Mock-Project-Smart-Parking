namespace SmartParking.OperationService.Application.Usecase.Appeals;

public sealed record EligibleAppealTargetDto(
    string TargetType,
    Guid TargetId,
    Guid SiteId,
    Guid TenantId,
    Guid SessionId,
    Guid? SessionFineId,
    Guid? PaymentOrderId,
    Guid? PaymentCollectionId,
    string Label,
    string? FineCode,
    decimal EligibleAmount,
    decimal RefundableRemainingAmount,
    string Currency,
    string PaymentState,
    DateTimeOffset OccurredAt,
    Guid? ExistingAppealId,
    string? ExistingAppealStatus);
