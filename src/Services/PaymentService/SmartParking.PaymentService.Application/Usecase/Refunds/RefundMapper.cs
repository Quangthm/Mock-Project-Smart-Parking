using SmartParking.PaymentService.Application.DTOs.Refunds;
using SmartParking.PaymentService.Domain.Entities;

namespace SmartParking.PaymentService.Application.Usecase.Refunds;

internal static class RefundMapper
{
    public static RefundRequestDto ToDto(RefundRequest r) =>
        new(
            r.Id,
            r.TenantId,
            r.PaymentOrderId,
            r.SourceCollectionId ?? r.CollectionId,
            r.SourceReferenceType,
            r.SourceReferenceId,
            r.RefundReasonCode,
            r.Amount,
            r.Reason,
            r.EvidenceUrl,
            r.Status,
            r.ApprovedBy,
            r.HandledByOwner,
            r.CreatedAt,
            r.UpdatedAt);
}
