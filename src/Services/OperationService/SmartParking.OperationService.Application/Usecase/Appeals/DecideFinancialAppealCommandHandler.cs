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
        var scope = await authorizer.RequireSiteAppealReviewerAsync(command.SiteId, ct);
        var req = command.Request;
        var decision = req.Decision.Trim().ToUpperInvariant();
        var now = clock.GetUtcNow();

        var appeal = await appeals.GetByIdAsync(command.AppealId, ct);
        if (appeal is null || appeal.SiteId != scope.SiteId || appeal.TenantId != scope.TenantId)
            throw new ReservationGateException(404, "APPEAL_NOT_FOUND", "Financial appeal was not found for this site.");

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

        if (appeal.TargetType == FinancialAppeal.TargetIssuedUnpaidFine)
        {
            await DecideIssuedUnpaidFineAsync(appeal, scope, approvedAmount, req.DecisionNote, now, ct);
        }
        else
        {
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
        }

        var acceptHistory = FinancialAppealHistory.Record(
            appeal.Id, scope.UserId, scope.Role, previous, appeal.Status, $"APPEAL_ACCEPTED_{appeal.ResolutionMode}", req.DecisionNote, now);
        await appeals.AddHistoryAsync(acceptHistory, ct);
        await work.SaveChangesAsync(ct);

        await PublishAsync(appeal, now, ct);
        return FinancialAppealMapper.ToDto(appeal, await appeals.ListHistoryAsync(appeal.Id, ct));
    }

    private async Task DecideIssuedUnpaidFineAsync(
        FinancialAppeal appeal,
        AppealSiteActor scope,
        decimal approvedAmount,
        string decisionNote,
        DateTimeOffset now,
        CancellationToken ct)
    {
        var fine = await fines.GetByIdAsync(appeal.SessionFineId ?? appeal.TargetId, ct)
            ?? throw new ReservationGateException(404, "SESSION_FINE_NOT_FOUND", "Issued fine was not found.");
        var session = await sessions.FindByIdAsync(fine.SessionId, ct)
            ?? throw new ReservationGateException(404, "PARKING_SESSION_NOT_FOUND", "Linked session was not found.");

        if (!string.IsNullOrWhiteSpace(session.NormalizedPlate))
            await guards.LockVehicleAsync(session.NormalizedPlate, ct);
        await guards.LockSiteAsync(session.SiteId, ct);

        if (approvedAmount > fine.OriginalAmount)
            throw new ReservationGateException(422, "APPEAL_AMOUNT_EXCEEDS_ELIGIBLE", "Approved adjustment cannot exceed original fine amount.");

        // Check whether checkout has already paid or committed a durable preparation cutoff (AC-132 / AC-133).
        if (session.CheckoutPaidAt.HasValue && session.CheckoutPaymentOrderId.HasValue)
        {
            var settled = await paymentClient.ListEligibleSettledOrdersAsync(appeal.DriverAccountId, ct);
            var matched = settled.FirstOrDefault(o => o.OrderId == session.CheckoutPaymentOrderId.Value);
            if (matched is not null)
            {
                var refund = await paymentClient.RequestAppealRefundAsync(
                    new AppealRefundCreationRequest(
                        appeal.Id,
                        appeal.TenantId,
                        appeal.SiteId,
                        appeal.DriverAccountId,
                        matched.OrderId,
                        matched.CollectionId,
                        approvedAmount,
                        FinancialAppeal.TargetPaidCheckoutFine,
                        decisionNote,
                        appeal.EvidenceUrl,
                        $"appeal-refund:{appeal.Id:N}"),
                    ct);

                appeal.Accept(
                    scope.UserId,
                    approvedAmount,
                    FinancialAppeal.ResolutionSettledRefundRequested,
                    decisionNote,
                    now,
                    refundRequestId: refund.RefundRequestId,
                    refundStatusSnapshot: refund.Status);
                return;
            }
        }

        // A retry can leave an unbound preparation. The linked order owns the active cutoff.
        var linkedPrep = session.CheckoutPaymentOrderId is { } activeOrderId
            ? await preparations.GetByOrderIdAsync(activeOrderId, ct)
            : null;
        var latestPrep = linkedPrep ?? await preparations.GetLatestBySessionAsync(session.Id, ct);
        var hasActiveFrozenCutoff = latestPrep is not null &&
            latestPrep.CutoffAt >= fine.IssuedAt &&
            ((latestPrep.PaymentOrderId.HasValue && session.CheckoutPaymentOrderId == latestPrep.PaymentOrderId) ||
             (!latestPrep.PaymentOrderId.HasValue && session.ExitTime is null));

        if (hasActiveFrozenCutoff)
        {
            if (latestPrep!.PaymentOrderId is { } prepOrderId && prepOrderId != Guid.Empty)
                appeal.LinkPaymentOrder(prepOrderId, now);
            else if (session.CheckoutPaymentOrderId is { } sessionOrderId && sessionOrderId != Guid.Empty)
                appeal.LinkPaymentOrder(sessionOrderId, now);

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
        if (reducible <= 0)
            throw new ReservationGateException(409, "FINE_ALREADY_ADJUSTED", "No unpaid fine balance remains to waive.");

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
