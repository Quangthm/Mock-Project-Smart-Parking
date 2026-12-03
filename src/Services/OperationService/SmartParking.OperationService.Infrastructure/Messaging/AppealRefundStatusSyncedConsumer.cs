using MassTransit;
using SmartParking.OperationService.Domain.Entities;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;

namespace SmartParking.OperationService.Infrastructure.Messaging;

public sealed class AppealRefundStatusSyncedConsumer(
    IFinancialAppealRepository appeals,
    IOperationsConcurrency guards,
    IUnitOfWork work) : IConsumer<RefundStatusChangedV1>
{
    public async Task Consume(ConsumeContext<RefundStatusChangedV1> context)
    {
        var msg = context.Message;
        if (!string.Equals(msg.SourceReferenceType, "FINANCIAL_APPEAL", StringComparison.OrdinalIgnoreCase)
            || msg.SourceReferenceId is not { } appealId
            || appealId == Guid.Empty)
        {
            return;
        }

        var ct = context.CancellationToken;
        var observed = await appeals.GetByIdAsync(appealId, ct);
        if (observed is null)
            return;

        await using var transaction = await work.BeginTransactionAsync(ct);
        await guards.LockSiteAsync(observed.SiteId, ct);
        var appeal = await appeals.GetCurrentAsync(appealId, ct);
        if (appeal is null)
            return;
        if (msg.PaymentOrderId == Guid.Empty || msg.TenantId != appeal.TenantId ||
            (appeal.PaymentOrderId.HasValue && appeal.PaymentOrderId != msg.PaymentOrderId) ||
            (msg.DriverAccountId.HasValue && msg.DriverAccountId != appeal.DriverAccountId))
            throw new InvalidOperationException("Payment refund status conflicts with the appeal scope.");
        if (appeal.TargetType == FinancialAppeal.TargetIssuedUnpaidFine &&
            (appeal.ResolutionMode is not (FinancialAppeal.ResolutionPostCutoffAdjustment or
                FinancialAppeal.ResolutionSettledRefundRequested) ||
             msg.Amount <= 0m || msg.Amount != appeal.ApprovedAdjustmentAmount - appeal.PreCutoffWaivedAmount))
            throw new InvalidOperationException("Payment refund amount conflicts with the accepted fine adjustment.");
        appeal.LinkPaymentOrder(msg.PaymentOrderId, msg.OccurredAt);
        appeal.AttachRefundOutcome(msg.RefundRequestId, msg.Status, msg.OccurredAt);
        await work.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }
}
