namespace SmartParking.OperationService.Application.Common.Interfaces.Services;

public sealed record AppealRefundCreationRequest(
    Guid AppealId,
    Guid TenantId,
    Guid SiteId,
    Guid DriverAccountId,
    Guid PaymentOrderId,
    Guid CollectionId,
    decimal Amount,
    string ReasonCode,
    string Reason,
    string? EvidenceUrl,
    string IdempotencyKey);
