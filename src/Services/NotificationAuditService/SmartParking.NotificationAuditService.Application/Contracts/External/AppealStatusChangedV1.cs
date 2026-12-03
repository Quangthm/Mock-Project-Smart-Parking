namespace SmartParking.OperationService.Application.Contracts.Appeals;

public sealed record AppealStatusChangedV1(
    Guid AppealId,
    string AppealNumber,
    Guid TenantId,
    Guid SiteId,
    Guid DriverAccountId,
    string Status,
    string? ResolutionMode,
    decimal? ApprovedAmount,
    Guid? RefundRequestId,
    string? RefundStatus,
    string? DecisionNote,
    DateTimeOffset OccurredAt);
