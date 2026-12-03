namespace SmartParking.PaymentService.Application.DTOs.Refunds;

public sealed record CreateAppealRefundRequestDto(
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
