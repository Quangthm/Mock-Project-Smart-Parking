using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MediatR;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.Common.Interfaces.Services;
using SmartParking.OperationService.Application.Common.Models.Exceptions;
using SmartParking.OperationService.Application.Reservations;
using SmartParking.OperationService.Domain.Entities;

namespace SmartParking.OperationService.Application.Usecase.Appeals;

public sealed class SubmitFinancialAppealCommandHandler(
    ICurrentActor actor,
    ISessionFineRepository fines,
    IParkingSessionRepository sessions,
    IReservationBookingRepository bookings,
    IFinancialAppealRepository appeals,
    IAppealPaymentClient paymentClient,
    IAppealNotificationPublisher notifier,
    IUnitOfWork work,
    TimeProvider clock)
    : IRequestHandler<SubmitFinancialAppealCommand, FinancialAppealDto>
{
    public async Task<FinancialAppealDto> Handle(SubmitFinancialAppealCommand command, CancellationToken ct)
    {
        var (userId, accountId) = AdmissionActor.RequireDriver(actor);
        var req = command.Request;
        var key = string.IsNullOrWhiteSpace(command.IdempotencyKey) ? null : command.IdempotencyKey.Trim();
        var payloadHash = ComputePayloadHash(req);

        if (key is not null)
        {
            var existingByKey = await appeals.FindByIdempotencyKeyAsync(accountId, key, ct);
            if (existingByKey is not null)
            {
                if (!string.Equals(existingByKey.IdempotencyPayloadHash, payloadHash, StringComparison.Ordinal))
                    throw new ReservationGateException(409, "IDEMPOTENCY_PAYLOAD_MISMATCH", "Idempotency key was reused with different appeal details.");
                var existingHistory = await appeals.ListHistoryAsync(existingByKey.Id, ct);
                return FinancialAppealMapper.ToDto(existingByKey, existingHistory, isReplayed: true);
            }
        }

        if (await appeals.HasExistingForTargetAsync(accountId, req.TargetType, req.TargetId, ct))
            throw new ReservationGateException(409, "DUPLICATE_APPEAL", "An appeal has already been submitted for this target.");

        Guid tenantId;
        Guid siteId;
        Guid? sessionId = null;
        Guid? fineId = null;
        Guid? paymentOrderId = null;
        Guid? collectionId = null;
        decimal maxEligible;

        if (req.TargetType == FinancialAppeal.TargetIssuedUnpaidFine)
        {
            var fine = await fines.GetByIdAsync(req.TargetId, ct);
            if (fine is null && req.SessionFineId.HasValue)
                fine = await fines.GetByIdAsync(req.SessionFineId.Value, ct);
            if (fine is null)
                throw new ReservationGateException(422, "APPEAL_TARGET_INELIGIBLE", "Only an officially issued unpaid fine can be appealed before checkout.");

            var session = await sessions.FindByIdAsync(fine.SessionId, ct)
                ?? throw new ReservationGateException(404, "PARKING_SESSION_NOT_FOUND", "Parking session was not found.");
            var ownerAccountId = fine.AccountId ?? session.AccountId;
            if (ownerAccountId != accountId)
                throw new ReservationGateException(403, "FORBIDDEN_TARGET_ACCESS", "You can only appeal charges or fines belonging to your own account.");
            if (!fine.IsOpenForAppealOrCheckout() || session.ExitTime is not null)
                throw new ReservationGateException(422, "APPEAL_TARGET_INELIGIBLE", "Issued unpaid fine appeal requires an open session with an active unpaid fine.");

            tenantId = fine.TenantId;
            siteId = fine.SiteId;
            sessionId = session.Id;
            fineId = fine.Id;
            paymentOrderId = session.CheckoutPaymentOrderId;
            maxEligible = fine.AdjustedAmount;
        }
        else
        {
            var settledOrders = await paymentClient.ListEligibleSettledOrdersAsync(accountId, ct);
            SettledOrderForAppeal? matchedOrder = null;

            if (req.TargetType == FinancialAppeal.TargetPaidCheckoutFine)
            {
                var fine = await fines.GetByIdAsync(req.SessionFineId ?? req.TargetId, ct);
                if (fine is not null)
                {
                    var session = await sessions.FindByIdAsync(fine.SessionId, ct);
                    var ownerAccountId = fine.AccountId ?? session?.AccountId;
                    if (ownerAccountId != accountId)
                        throw new ReservationGateException(403, "FORBIDDEN_TARGET_ACCESS", "You do not own this fine.");

                    matchedOrder = settledOrders.FirstOrDefault(o =>
                        o.OrderId == req.TargetId || (o.SessionId == fine.SessionId && o.PenaltyFee > 0));
                    fineId = fine.Id;
                }
            }

            matchedOrder ??= settledOrders.FirstOrDefault(o => o.OrderId == req.TargetId);

            if (matchedOrder is null)
            {
                var booking = await bookings.FindBookingAsync(req.TargetId, ct);
                if (booking is not null && booking.AccountId == accountId)
                {
                    var cancellationReason = await bookings.FindZeroDispositionReasonAsync(booking.Id, accountId, ct);
                    if (string.Equals(cancellationReason, "FACILITY_FAILURE", StringComparison.OrdinalIgnoreCase))
                        throw new ReservationGateException(422, "FACILITY_FAILURE_APPEAL_NOT_ALLOWED", "Facility-failure cancellation explanations are visible directly in booking details and do not require an appeal.");
                }
                else if (booking is not null && booking.AccountId != accountId)
                {
                    throw new ReservationGateException(403, "FORBIDDEN_TARGET_ACCESS", "You do not own this reservation or charge.");
                }

                var foreignFine = await fines.GetByIdAsync(req.TargetId, ct);
                if (foreignFine is not null)
                {
                    var s = await sessions.FindByIdAsync(foreignFine.SessionId, ct);
                    if ((foreignFine.AccountId ?? s?.AccountId) != accountId)
                        throw new ReservationGateException(403, "FORBIDDEN_TARGET_ACCESS", "You do not own this fine.");
                }

                throw new ReservationGateException(422, "APPEAL_TARGET_INELIGIBLE", "The selected target is not an eligible settled charge or issued fine.");
            }

            maxEligible = req.TargetType == FinancialAppeal.TargetPaidCheckoutFine
                ? Math.Min(matchedOrder.PenaltyFee, matchedOrder.RemainingRefundableAmount)
                : Math.Min(matchedOrder.BaseParkingFee, matchedOrder.RemainingRefundableAmount);
            if (maxEligible <= 0)
                throw new ReservationGateException(422, "APPEAL_TARGET_INELIGIBLE", "No refundable amount remains for the selected charge.");

            tenantId = matchedOrder.TenantId;
            siteId = matchedOrder.SiteId;
            sessionId = matchedOrder.SessionId;
            paymentOrderId = matchedOrder.OrderId;
            collectionId = matchedOrder.CollectionId;
        }

        if (req.RequestedAdjustmentAmount.HasValue && req.RequestedAdjustmentAmount.Value > maxEligible)
            throw new ReservationGateException(422, "APPEAL_AMOUNT_EXCEEDS_ELIGIBLE", $"Requested amount ({req.RequestedAdjustmentAmount.Value:N0}) exceeds eligible amount ({maxEligible:N0}).");

        var now = clock.GetUtcNow();
        var appealId = Guid.NewGuid();
        var appealNumber = $"APL-{now:yyyyMMdd}-{appealId.ToString("N")[..6].ToUpperInvariant()}";

        var appeal = FinancialAppeal.Submit(
            appealId,
            appealNumber,
            tenantId,
            siteId,
            accountId,
            req.TargetType,
            req.TargetId,
            sessionId,
            fineId,
            paymentOrderId,
            collectionId,
            key,
            payloadHash,
            req.Reason,
            req.EvidenceUrl,
            req.RequestedAdjustmentAmount ?? maxEligible,
            now);

        var history = FinancialAppealHistory.Record(
            appeal.Id,
            userId,
            "DRIVER",
            null,
            FinancialAppeal.StatusSubmitted,
            "APPEAL_SUBMITTED",
            req.Reason,
            now);

        await appeals.AddAsync(appeal, ct);
        await appeals.AddHistoryAsync(history, ct);
        await work.SaveChangesAsync(ct);

        await notifier.PublishStatusChangedAsync(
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
            null,
            now,
            ct);

        return FinancialAppealMapper.ToDto(appeal, [history]);
    }

    private static string ComputePayloadHash(SubmitFinancialAppealRequest req)
    {
        var canonical = JsonSerializer.Serialize(new
        {
            req.TargetType,
            req.TargetId,
            req.SessionFineId,
            Reason = req.Reason.Trim(),
            EvidenceUrl = req.EvidenceUrl?.Trim(),
            req.RequestedAdjustmentAmount
        });
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }
}
