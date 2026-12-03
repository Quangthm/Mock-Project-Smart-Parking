using MediatR;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.Common.Interfaces.Services;

namespace SmartParking.OperationService.Application.Usecase.ReservationGate;

public sealed class SimulatePaidGateDepartureCommandHandler(
    IParkingSessionRepository sessions,
    IReservationRepository reservations,
    ISlotAllocationRepository allocations,
    IOperationsConcurrency guards,
    IUnitOfWork work,
    IOccupancyOutboxStore realtimeOutbox,
    ISessionFineRepository? fines = null,
    IFinancialAppealRepository? appeals = null,
    IAppealPaymentClient? appealPaymentClient = null) : IRequestHandler<SimulatePaidGateDepartureCommand>
{
    public async Task Handle(SimulatePaidGateDepartureCommand request, CancellationToken ct)
    {
        var observed = request.ReferenceType switch
        {
            "PARKING_SESSION" => await sessions.FindForUpdateAsync(request.TenantId, request.SiteId, request.ReferenceId, ct),
            "RESERVATION" => await sessions.FindByReservationAsync(request.TenantId, request.SiteId, request.ReferenceId, true, ct)
                ?? await sessions.FindByReservationAsync(request.TenantId, request.SiteId, request.ReferenceId, false, ct),
            _ => null
        };
        if (observed is null || observed.CheckoutPaymentOrderId != request.PaymentOrderId || request.PaymentOrderId == Guid.Empty)
            return;

        Guid? settledAccountId = null;

        await using (var transaction = await work.BeginTransactionAsync(ct))
        {
            await guards.LockVehicleAsync(observed.NormalizedPlate!, ct);
            await guards.LockSiteAsync(request.SiteId, ct);
            var session = await sessions.FindForUpdateAsync(request.TenantId, request.SiteId, observed.Id, ct);
            if (session is null || session.CheckoutPaymentOrderId != request.PaymentOrderId ||
                request.OccurredAt < session.EntryTime)
                return;
            if (session.CheckoutPaidAt is { } recorded)
            {
                // PostgreSQL stores timestamps at microsecond precision.
                if (recorded.UtcTicks / 10 != request.OccurredAt.UtcTicks / 10) return;
            }
            else
            {
                if (!session.RecordCheckoutSettlement(request.PaymentOrderId, request.OccurredAt)) return;
                if (fines is not null)
                {
                    var openFines = await fines.ListOpenBySessionAsync(session.Id, ct);
                    foreach (var fine in openFines)
                        fine.MarkPaid(request.OccurredAt);
                }

                var departed = session.ExitTime is null;
                if (departed)
                {
                    if (session.ReservationId is { } reservationId)
                    {
                        var reservation = await reservations.FindForUpdateAsync(request.TenantId, request.SiteId, reservationId, ct)
                            ?? throw new InvalidOperationException("The paid parking session has no reservation.");
                        reservation.CompleteParking();
                    }
                    await GateDeparture.RecordAsync(session, allocations, session.CheckoutPaidAt!.Value, null, ct);
                }
                realtimeOutbox.AddSnapshotRequired(request.SiteId, request.OccurredAt,
                    departed ? ["bookings", "full-layout", "capacity-summary"] : ["bookings"]);
                await work.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
            }
            settledAccountId = session.AccountId;
        }

        // Post-commit trigger for any post-cutoff appeals waiting on this settled order (AC-133 / AC-135).
        if (appeals is not null && appealPaymentClient is not null && settledAccountId.HasValue)
        {
            var byOrder = await appeals.ListAcceptedPostCutoffByOrderAsync(request.PaymentOrderId, ct);
            var bySession = await appeals.ListAcceptedPostCutoffBySessionAsync(observed.Id, ct);
            var pendingPostCutoffAppeals = byOrder
                .Concat(bySession.Where(a => !a.PaymentOrderId.HasValue || a.PaymentOrderId == request.PaymentOrderId))
                .Where(a => a.RefundRequestId is null && a.TenantId == request.TenantId &&
                    a.SiteId == request.SiteId && a.SessionId == observed.Id && a.DriverAccountId == settledAccountId)
                .DistinctBy(a => a.Id)
                .ToArray();
            if (pendingPostCutoffAppeals.Length > 0)
            {
                var settledOrders = await appealPaymentClient.ListEligibleSettledOrdersAsync(settledAccountId.Value, ct);
                var matched = settledOrders.SingleOrDefault(o => o.OrderId == request.PaymentOrderId &&
                    o.TenantId == request.TenantId && o.SiteId == request.SiteId && o.SessionId == observed.Id &&
                    o.CollectionId != Guid.Empty);
                if (matched is null)
                    throw new InvalidOperationException("Payment has not supplied the settled collection for this appeal refund.");

                foreach (var appeal in pendingPostCutoffAppeals)
                {
                    var refund = await appealPaymentClient.RequestAppealRefundAsync(
                        new AppealRefundCreationRequest(
                            appeal.Id,
                            appeal.TenantId,
                            appeal.SiteId,
                            appeal.DriverAccountId,
                            matched.OrderId,
                            matched.CollectionId,
                            appeal.OutstandingAdjustmentAmount,
                            Domain.Entities.FinancialAppeal.TargetPaidCheckoutFine,
                            appeal.DecisionNote ?? "Post-cutoff appeal adjustment refund",
                            appeal.EvidenceUrl,
                            $"appeal-refund:{appeal.Id:N}"),
                        ct);
                    if (refund.PaymentOrderId != request.PaymentOrderId || refund.Amount != appeal.OutstandingAdjustmentAmount)
                        throw new InvalidOperationException("Payment returned conflicting appeal refund evidence.");

                    await using var refundUpdate = await work.BeginTransactionAsync(ct);
                    await guards.LockSiteAsync(request.SiteId, ct);
                    var current = await appeals.GetCurrentAsync(appeal.Id, ct)
                        ?? throw new InvalidOperationException("The accepted appeal is missing.");
                    if (current.PaymentOrderId.HasValue && current.PaymentOrderId != request.PaymentOrderId)
                        throw new InvalidOperationException("Payment order conflicts with the accepted appeal.");
                    current.LinkPaymentOrder(request.PaymentOrderId, refund.CreatedAt);
                    current.AttachRefundOutcome(refund.RefundRequestId, refund.Status, refund.CreatedAt);
                    await work.SaveChangesAsync(ct);
                    await refundUpdate.CommitAsync(ct);
                }
            }
        }
    }
}
