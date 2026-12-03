using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.Common.Interfaces.Services;
using SmartParking.OperationService.Application.Common.Models.Exceptions;
using SmartParking.OperationService.Domain.Entities;

namespace SmartParking.OperationService.Application.Usecase.Appeals;

internal sealed class SettledFineAppealRefund(
    IAppealPaymentClient payment, IFinancialAppealRepository appeals, IOperationsConcurrency guards, IUnitOfWork work)
{
    public async Task<SettledOrderForAppeal?> FindCollectionAsync(
        Guid accountId, Guid tenantId, Guid siteId, Guid sessionId, Guid orderId, CancellationToken ct)
    {
        var orders = await payment.ListEligibleSettledOrdersAsync(accountId, ct);
        var matches = orders.Where(o => o.OrderId == orderId).Take(2).ToArray();
        return matches is [var match] && match.TenantId == tenantId && match.SiteId == siteId &&
            match.SessionId == sessionId && match.CollectionId != Guid.Empty && match.OrderStatus == "PAID" &&
            match.PaidAmount > 0m ? match : null;
    }

    // Settlement can discover an adjustment accepted before Payment supplied a collection.
    public async Task<FinancialAppeal> BindForSettlementAsync(
        FinancialAppeal observed, SettledOrderForAppeal collection, CancellationToken ct)
    {
        await using var transaction = await work.BeginTransactionAsync(ct);
        await guards.LockSiteAsync(observed.SiteId, ct);
        var current = await appeals.GetCurrentAsync(observed.Id, ct)
            ?? throw new InvalidOperationException("The accepted appeal is missing.");
        if (current.TenantId != collection.TenantId || current.SiteId != collection.SiteId ||
            current.SessionId != collection.SessionId || current.Status != FinancialAppeal.StatusAccepted)
            throw new InvalidOperationException("The settled order conflicts with the accepted appeal.");
        current.BindSettledCollection(collection.OrderId, collection.CollectionId, collection.PaidAt);
        await work.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return current;
    }

    public async Task<FinancialAppeal> RequestAsync(FinancialAppeal appeal, CancellationToken ct)
    {
        if (appeal.RefundRequestId.HasValue) return appeal;
        if (appeal.Status != FinancialAppeal.StatusAccepted ||
            appeal.ResolutionMode != FinancialAppeal.ResolutionPostCutoffAdjustment ||
            appeal.PaymentOrderId is not { } orderId || appeal.PaymentCollectionId is not { } collectionId ||
            appeal.OutstandingAdjustmentAmount <= 0 ||
            appeal.OutstandingAdjustmentAmount != appeal.ApprovedAdjustmentAmount - appeal.PreCutoffWaivedAmount)
            throw new InvalidOperationException("The accepted fine adjustment has no matching settled obligation.");

        var request = new AppealRefundCreationRequest(appeal.Id, appeal.TenantId, appeal.SiteId, appeal.DriverAccountId,
            orderId, collectionId, appeal.OutstandingAdjustmentAmount, FinancialAppeal.TargetPaidCheckoutFine,
            appeal.DecisionNote ?? "Post-cutoff appeal adjustment refund", appeal.EvidenceUrl, $"appeal-refund:{appeal.Id:N}");
        var refund = await payment.RequestAppealRefundAsync(request, ct);
        if (refund.PaymentOrderId != orderId || refund.Amount != request.Amount || refund.RefundRequestId == Guid.Empty)
            throw InvalidEvidence();

        await using var transaction = await work.BeginTransactionAsync(ct);
        await guards.LockSiteAsync(request.SiteId, ct);
        var current = await appeals.GetCurrentAsync(request.AppealId, ct);
        if (current is null || current.TenantId != request.TenantId || current.SiteId != request.SiteId ||
            current.DriverAccountId != request.DriverAccountId || current.PaymentOrderId != orderId ||
            current.PaymentCollectionId != collectionId || current.ApprovedAdjustmentAmount - current.PreCutoffWaivedAmount != request.Amount)
            throw InvalidEvidence();
        try
        {
            current.AttachRefundOutcome(refund.RefundRequestId, refund.Status, refund.CreatedAt);
        }
        catch (InvalidOperationException)
        {
            throw InvalidEvidence();
        }
        await work.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return current;
    }

    private static ReservationGateException InvalidEvidence() =>
        new(503, "OWNER_CONTRACT_INVALID", "Payment refund evidence conflicts with the accepted fine adjustment.");
}
