namespace SmartParking.PaymentService.Application.DTOs.Refunds;

public sealed record RefundRequestDto(
    Guid RefundRequestId,
    Guid TenantId,
    Guid PaymentOrderId,
    Guid? SourceCollectionId,
    string? SourceReferenceType,
    Guid? SourceReferenceId,
    string? RefundReasonCode,
    decimal Amount,
    string Reason,
    string? EvidenceUrl,
    string Status,
    Guid? ApprovedBy,
    bool HandledByOwner,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);
