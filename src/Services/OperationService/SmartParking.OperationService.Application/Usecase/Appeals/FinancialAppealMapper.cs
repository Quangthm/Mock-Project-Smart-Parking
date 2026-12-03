using SmartParking.OperationService.Domain.Entities;

namespace SmartParking.OperationService.Application.Usecase.Appeals;

internal static class FinancialAppealMapper
{
    public static FinancialAppealDto ToDto(
        FinancialAppeal appeal,
        IReadOnlyList<FinancialAppealHistory>? history = null,
        bool isReplayed = false) =>
        new(
            appeal.Id,
            appeal.AppealNumber,
            appeal.TenantId,
            appeal.SiteId,
            appeal.DriverAccountId,
            appeal.TargetType,
            appeal.TargetId,
            appeal.SessionId,
            appeal.SessionFineId,
            appeal.PaymentOrderId,
            appeal.PaymentCollectionId,
            appeal.Reason,
            appeal.EvidenceUrl,
            appeal.RequestedAdjustmentAmount,
            appeal.ApprovedAdjustmentAmount,
            appeal.Status,
            appeal.ResolutionMode,
            appeal.PreCutoffWaivedAmount,
            appeal.OutstandingAdjustmentAmount,
            appeal.RefundRequestId,
            appeal.RefundStatusSnapshot,
            appeal.EscalatedToOwner,
            appeal.DecisionNote,
            appeal.DecidedBy,
            appeal.DecidedAt,
            appeal.CreatedAt,
            appeal.UpdatedAt,
            history?.Select(h => new FinancialAppealHistoryDto(
                h.Id, h.ActorId, h.ActorRole, h.FromStatus, h.ToStatus, h.Action, h.Note, h.CreatedAt)).ToArray(),
            isReplayed);
}
