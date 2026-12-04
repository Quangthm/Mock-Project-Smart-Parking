using System.Text.Json;
using MediatR;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.Common.Interfaces.Services;
using SmartParking.OperationService.Application.Common.Models.Exceptions;
using SmartParking.OperationService.Domain.Entities;

namespace SmartParking.OperationService.Application.Usecase.Appeals;

public sealed class DecideFinancialAppealCommandHandler(
    ISiteAppealAuthorizer authorizer,
    IFinancialAppealRepository appeals,
    ISessionFineRepository fines,
    IParkingSessionRepository sessions,
    ISessionCheckoutPreparationRepository preparations,
    IOperationsConcurrency guards,
    IAppealPaymentClient paymentClient,
    IAppealNotificationPublisher notifier,
    IUnitOfWork work,
    TimeProvider clock)
    : IRequestHandler<DecideFinancialAppealCommand, FinancialAppealDto>
{
    public async Task<FinancialAppealDto> Handle(DecideFinancialAppealCommand command, CancellationToken ct)
    {
        var scope = await authorizer.RequireSiteAppealReviewerAsync(command.SiteId, command.AppealId, ct);
        var req = command.Request;
        var decision = req.Decision.Trim().ToUpperInvariant();
        var now = clock.GetUtcNow();

        var appeal = await appeals.GetByIdAsync(command.AppealId, ct);
        if (appeal is null || appeal.SiteId != scope.SiteId || appeal.TenantId != scope.TenantId)
            throw new ReservationGateException(404, "APPEAL_NOT_FOUND", "Financial appeal was not found for this site.");

        if (appeal.TargetType == FinancialAppeal.TargetIssuedUnpaidFine)
            return await DecideIssuedFineAsync(appeal, scope, req, decision, ct);

        if (appeal.Status is not (FinancialAppeal.StatusSubmitted or FinancialAppeal.StatusInReview))
            throw new ReservationGateException(409, "INVALID_APPEAL_TRANSITION", $"Appeal in state '{appeal.Status}' has already been decided.");

        var previous = appeal.Status;

        if (decision == FinancialAppeal.StatusRejected)
        {
            appeal.Reject(scope.UserId, req.DecisionNote, now);
            var rejectHistory = FinancialAppealHistory.Record(
                appeal.Id, scope.UserId, scope.Role, previous, appeal.Status, "APPEAL_REJECTED", req.DecisionNote, now);
            await appeals.AddHistoryAsync(rejectHistory, ct);
            await work.SaveChangesAsync(ct);

            await PublishAsync(appeal, now, ct);
            return FinancialAppealMapper.ToDto(appeal, await appeals.ListHistoryAsync(appeal.Id, ct));
        }

        var approvedAmount = req.ApprovedAdjustmentAmount ?? appeal.RequestedAdjustmentAmount ?? 0m;
        if (approvedAmount <= 0)
            throw new ReservationGateException(400, "INVALID_APPROVED_AMOUNT", "Approved adjustment amount must be greater than zero.");

        if (appeal.PaymentOrderId is null || appeal.PaymentCollectionId is null)
            throw new ReservationGateException(422, "SETTLEMENT_REFERENCE_MISSING", "Settled payment order and collection references are required for refund authorization.");

        var refund = await paymentClient.RequestAppealRefundAsync(
            new AppealRefundCreationRequest(
                appeal.Id,
                appeal.TenantId,
                appeal.SiteId,
                appeal.DriverAccountId,
                appeal.PaymentOrderId.Value,
                appeal.PaymentCollectionId.Value,
                approvedAmount,
                appeal.TargetType,
                req.DecisionNote,
                appeal.EvidenceUrl,
                $"appeal-refund:{appeal.Id:N}"),
            ct);

        appeal.Accept(
            scope.UserId,
            approvedAmount,
            FinancialAppeal.ResolutionSettledRefundRequested,
            req.DecisionNote,
            now,
            refundRequestId: refund.RefundRequestId,
            refundStatusSnapshot: refund.Status);

        var acceptHistory = FinancialAppealHistory.Record(
            appeal.Id, scope.UserId, scope.Role, previous, appeal.Status, $"APPEAL_ACCEPTED_{appeal.ResolutionMode}", req.DecisionNote, now);
        await appeals.AddHistoryAsync(acceptHistory, ct);
        await work.SaveChangesAsync(ct);

        await PublishAsync(appeal, now, ct);
        return FinancialAppealMapper.ToDto(appeal, await appeals.ListHistoryAsync(appeal.Id, ct));
    }

    private async Task<FinancialAppealDto> DecideIssuedFineAsync(
        FinancialAppeal observed, AppealSiteActor scope, DecideFinancialAppealRequest req, string decision, CancellationToken ct)
    {
        var fineId = observed.SessionFineId ?? observed.TargetId;
        var sessionId = observed.SessionId ?? (await fines.GetByIdAsync(fineId, ct))?.SessionId;
        var locator = sessionId.HasValue ? await sessions.FindByIdAsync(sessionId.Value, ct) : null;
        if (locator is null || locator.TenantId != scope.TenantId || locator.SiteId != scope.SiteId)
            throw new ReservationGateException(404, "PARKING_SESSION_NOT_FOUND", "Linked session was not found.");

        var refunds = new SettledFineAppealRefund(paymentClient, appeals, guards, work);
        var (appeal, replay, lookupOrder) = await DecideUnderGuardsAsync(null);
        if (lookupOrder is { } orderId)
        {
            var collection = await refunds.FindCollectionAsync(appeal.DriverAccountId, scope.TenantId, scope.SiteId,
                locator.Id, orderId, ct) ?? throw MissingCollection();
            (appeal, replay, _) = await DecideUnderGuardsAsync(collection);
        }

        if (!replay) await PublishAsync(appeal, appeal.DecidedAt!.Value, ct);
        if (appeal.PaymentCollectionId.HasValue && !appeal.RefundRequestId.HasValue &&
            appeal.ResolutionMode == FinancialAppeal.ResolutionPostCutoffAdjustment)
            appeal = await refunds.RequestAsync(appeal, ct);
        return FinancialAppealMapper.ToDto(appeal, await appeals.ListHistoryAsync(appeal.Id, ct), replay);

        async Task<(FinancialAppeal Appeal, bool Replay, Guid? LookupOrder)> DecideUnderGuardsAsync(SettledOrderForAppeal? evidence)
        {
            await using var transaction = await work.BeginTransactionAsync(ct);
            if (!string.IsNullOrWhiteSpace(locator.NormalizedPlate))
                await guards.LockVehicleAsync(locator.NormalizedPlate, ct);
            await guards.LockSiteAsync(scope.SiteId, ct);
            var current = await appeals.GetCurrentAsync(observed.Id, ct);
            var session = await sessions.FindForUpdateAsync(scope.TenantId, scope.SiteId, locator.Id, ct);
            var fine = await fines.GetCurrentAsync(fineId, ct);
            if (current is null || current.SiteId != scope.SiteId || current.TenantId != scope.TenantId ||
                current.TargetType != FinancialAppeal.TargetIssuedUnpaidFine || (current.SessionFineId ?? current.TargetId) != fineId ||
                session is null || session.NormalizedPlate != locator.NormalizedPlate ||
                fine is null || fine.TenantId != scope.TenantId || fine.SiteId != scope.SiteId ||
                fine.SessionId != session.Id || (current.SessionId.HasValue && current.SessionId != session.Id) ||
                (fine.AccountId ?? session.AccountId) != current.DriverAccountId)
                throw AppealNotFound();

            var previous = current.Status;
            var isReplay = previous is not (FinancialAppeal.StatusSubmitted or FinancialAppeal.StatusInReview);
            var paid = session.CheckoutPaidAt.HasValue;
            if (evidence is not null && (!paid || session.CheckoutPaymentOrderId != evidence.OrderId ||
                (current.PaymentCollectionId.HasValue && current.PaymentCollectionId != evidence.CollectionId)))
                throw MissingCollection();
            if (isReplay)
            {
                if (decision != previous || current.DecisionNote != req.DecisionNote.Trim() ||
                    (decision == FinancialAppeal.StatusAccepted && req.ApprovedAdjustmentAmount.HasValue &&
                     req.ApprovedAdjustmentAmount != current.ApprovedAdjustmentAmount))
                    throw new ReservationGateException(409, "INVALID_APPEAL_TRANSITION", "A different decision has already been recorded.");
                if (current.PaymentCollectionId.HasValue && (!paid || current.PaymentOrderId != session.CheckoutPaymentOrderId))
                    throw MissingCollection();
                if (!paid || current.PaymentCollectionId.HasValue || current.RefundRequestId.HasValue ||
                    current.ResolutionMode != FinancialAppeal.ResolutionPostCutoffAdjustment)
                    return (current, true, null);
            }

            var now = clock.GetUtcNow();
            if (decision == FinancialAppeal.StatusRejected)
                current.Reject(scope.UserId, req.DecisionNote, now);
            else
            {
                var amount = isReplay ? current.OutstandingAdjustmentAmount :
                    req.ApprovedAdjustmentAmount ?? current.RequestedAdjustmentAmount ?? 0m;
                if (amount <= 0)
                    throw new ReservationGateException(400, "INVALID_APPROVED_AMOUNT", "Approved adjustment amount must be greater than zero.");
                if (amount > fine.OriginalAmount)
                    throw new ReservationGateException(422, "APPEAL_AMOUNT_EXCEEDS_ELIGIBLE", "Approved adjustment cannot exceed original fine amount.");

                if (paid)
                {
                    if (session.CheckoutPaymentOrderId is not { } settledOrder || settledOrder == Guid.Empty ||
                        (current.PaymentOrderId.HasValue && current.PaymentOrderId != settledOrder))
                        throw MissingCollection();
                    if (evidence is null) return (current, isReplay, settledOrder);
                    if (amount > fine.AdjustedAmount || amount > evidence.PenaltyFee)
                        throw new ReservationGateException(422, "APPEAL_AMOUNT_EXCEEDS_ELIGIBLE", "Approved adjustment exceeds the settled fine.");
                    await VerifyFrozenFineAsync(settledOrder, fine, amount, ct);
                    current.BindSettledCollection(settledOrder, evidence.CollectionId, now);
                    if (!isReplay)
                        current.Accept(scope.UserId, amount, FinancialAppeal.ResolutionPostCutoffAdjustment,
                            req.DecisionNote, now, outstandingAdjustmentAmount: amount);
                }
                else
                    await DecideUnsettledAsync(current, fine, session, scope, amount, req.DecisionNote, now, ct);
            }

            if (!isReplay)
            {
                var action = decision == FinancialAppeal.StatusRejected ? "APPEAL_REJECTED" : $"APPEAL_ACCEPTED_{current.ResolutionMode}";
                await appeals.AddHistoryAsync(FinancialAppealHistory.Record(current.Id, scope.UserId, scope.Role,
                    previous, current.Status, action, req.DecisionNote, now), ct);
            }
            await work.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return (current, isReplay, null);
        }
    }

    private async Task VerifyFrozenFineAsync(Guid orderId, SessionFine fine, decimal amount, CancellationToken ct)
    {
        if (fine.Status != SessionFine.StatusPaid)
            throw MissingCollection();
        var preparation = await preparations.GetByOrderIdAsync(orderId, ct);
        if (preparation is null) return; // Historical paid orders may predate fine snapshots.
        if (preparation.SessionId != fine.SessionId || preparation.SiteId != fine.SiteId ||
            preparation.TenantId != fine.TenantId || preparation.CutoffAt < fine.IssuedAt)
            throw MissingCollection();

        // Payment reports an order-level penalty. A different fine on that order cannot fund this appeal.
        using var snapshot = JsonDocument.Parse(preparation.FrozenFineSnapshot);
        if (snapshot.RootElement.ValueKind != JsonValueKind.Array)
            throw MissingCollection();
        foreach (var line in snapshot.RootElement.EnumerateArray())
        {
            if (line.ValueKind == JsonValueKind.Object && line.TryGetProperty("fineId", out var id) &&
                id.ValueKind == JsonValueKind.String && id.TryGetGuid(out var fineId) && fineId == fine.Id &&
                line.TryGetProperty("adjustedAmount", out var value) && value.ValueKind == JsonValueKind.Number &&
                value.TryGetDecimal(out var frozen) && frozen >= amount)
                return;
        }
        throw MissingCollection();
    }

    private static ReservationGateException AppealNotFound() =>
        new(404, "APPEAL_NOT_FOUND", "Financial appeal was not found for this site.");

    private static ReservationGateException MissingCollection() =>
        new(503, "PAYMENT_SERVICE_UNAVAILABLE", "The settled fine collection cannot be verified. Retry the same decision.");

    private async Task DecideUnsettledAsync(FinancialAppeal appeal, SessionFine fine, ParkingSessionRow session,
        AppealSiteActor scope, decimal approvedAmount, string decisionNote, DateTimeOffset now, CancellationToken ct)
    {
        // A retry can leave an unbound preparation. The linked order owns the active cutoff.
        var linkedPrep = session.CheckoutPaymentOrderId is { } activeOrderId
            ? await preparations.GetByOrderIdAsync(activeOrderId, ct)
            : null;
        var latestPrep = linkedPrep ?? await preparations.GetLatestBySessionAsync(session.Id, ct);
        if (latestPrep is not null && (latestPrep.TenantId != scope.TenantId || latestPrep.SiteId != scope.SiteId ||
            latestPrep.SessionId != session.Id))
            throw new ReservationGateException(409, "CHECKOUT_ORDER_CONFLICT", "Checkout evidence conflicts with the appealed fine.");
        if (!fine.IsOpenForAppealOrCheckout())
            throw new ReservationGateException(409, "FINE_ALREADY_ADJUSTED", "No unpaid fine balance remains to waive.");
        var hasActiveFrozenCutoff = latestPrep is not null &&
            latestPrep.CutoffAt >= fine.IssuedAt &&
            ((latestPrep.PaymentOrderId.HasValue && session.CheckoutPaymentOrderId == latestPrep.PaymentOrderId) ||
             (!latestPrep.PaymentOrderId.HasValue && session.ExitTime is null));

        if (hasActiveFrozenCutoff)
        {
            // The settlement consumer selects pending refunds by the settled account, session and bound order.
            var orderId = latestPrep!.PaymentOrderId ?? session.CheckoutPaymentOrderId;
            if (session.AccountId != appeal.DriverAccountId ||
                (appeal.PaymentOrderId.HasValue && appeal.PaymentOrderId != orderId))
                throw new ReservationGateException(409, "CHECKOUT_ORDER_CONFLICT", "The checkout binding conflicts with the fine appeal.");
            if (orderId.HasValue) appeal.LinkPaymentOrder(orderId.Value, now);

            // Post-cutoff / in-flight preparation: preserve frozen order amounts & record outstanding adjustment (AC-133 / AC-134).
            appeal.Accept(
                scope.UserId,
                approvedAmount,
                FinancialAppeal.ResolutionPostCutoffAdjustment,
                decisionNote,
                now,
                outstandingAdjustmentAmount: approvedAmount);
            return;
        }

        // Pre-cutoff: waive or adjust the uncollected fine directly; never request a refund (AC-132).
        var reducible = Math.Min(approvedAmount, fine.AdjustedAmount);
        fine.ApplyPreCutoffAdjustment(reducible, now);
        appeal.Accept(
            scope.UserId,
            reducible,
            FinancialAppeal.ResolutionPreCutoffWaiver,
            decisionNote,
            now,
            preCutoffWaivedAmount: reducible);
    }

    private Task PublishAsync(FinancialAppeal appeal, DateTimeOffset now, CancellationToken ct) =>
        notifier.PublishStatusChangedAsync(
            appeal.Id,
            appeal.AppealNumber,
            appeal.TenantId,
            appeal.SiteId,
            appeal.DriverAccountId,
            appeal.Status,
            appeal.ResolutionMode,
            appeal.ApprovedAdjustmentAmount,
            appeal.RefundRequestId,
            appeal.RefundStatusSnapshot,
            appeal.DecisionNote,
            now,
            ct);
}
