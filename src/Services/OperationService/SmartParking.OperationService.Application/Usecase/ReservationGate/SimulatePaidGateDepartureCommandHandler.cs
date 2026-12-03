using MediatR;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.Common.Interfaces.Services;

namespace SmartParking.OperationService.Application.Usecase.ReservationGate;

public sealed record SimulatePaidGateDepartureCommand(
    Guid TenantId, Guid SiteId, string ReferenceType, Guid ReferenceId, Guid PaymentOrderId, DateTimeOffset OccurredAt) : IRequest;

public sealed class SimulatePaidGateDepartureCommandHandler(
    IParkingSessionRepository sessions,
    IReservationRepository reservations,
    ISlotAllocationRepository allocations,
    IOperationsConcurrency guards,
    IUnitOfWork work,
    IOperatorGateSlotClaims gateSlots,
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
            if (session is null || !session.RecordCheckoutSettlement(request.PaymentOrderId, request.OccurredAt))
                return;

            settledAccountId = session.AccountId;
            if (fines is not null)
            {
                var openFines = await fines.ListOpenBySessionAsync(session.Id, ct);
                foreach (var fine in openFines)
                    fine.MarkPaid(request.OccurredAt);
            }

            if (session.ExitTime is null)
            {
                if (session.ReservationId is { } reservationId)
                {
                    var reservation = await reservations.FindForUpdateAsync(request.TenantId, request.SiteId, reservationId, ct)
                        ?? throw new InvalidOperationException("The paid parking session has no reservation.");
                    reservation.CompleteParking();
                }
                await GateDeparture.RecordAsync(session, allocations, session.CheckoutPaidAt!.Value, null, ct);
            }
            // The consumer may own the outer transaction; the existing outbox broadcasts after its commit.
            realtimeOutbox.AddSnapshotRequired(request.SiteId, request.OccurredAt);
            await work.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            await GateDeparture.ReleaseScannedSlotAsync(session, gateSlots, ct);
        }

        // Post-commit trigger for any post-cutoff appeals waiting on this settled order (AC-133 / AC-135).
        if (appeals is not null && appealPaymentClient is not null && settledAccountId.HasValue)
        {
            var byOrder = await appeals.ListAcceptedPostCutoffByOrderAsync(request.PaymentOrderId, ct);
            var bySession = await appeals.ListAcceptedPostCutoffBySessionAsync(observed.Id, ct);
            var pendingPostCutoffAppeals = byOrder
                .Concat(bySession.Where(a => !a.PaymentOrderId.HasValue || a.PaymentOrderId == request.PaymentOrderId))
                .DistinctBy(a => a.Id)
                .ToArray();
            if (pendingPostCutoffAppeals.Length > 0)
            {
                var settledOrders = await appealPaymentClient.ListEligibleSettledOrdersAsync(settledAccountId.Value, ct);
                var matched = settledOrders.FirstOrDefault(o => o.OrderId == request.PaymentOrderId);
                if (matched is not null)
                {
                    foreach (var appeal in pendingPostCutoffAppeals)
                    {
                        appeal.LinkPaymentOrder(request.PaymentOrderId, request.OccurredAt);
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
                        appeal.AttachRefundOutcome(refund.RefundRequestId, refund.Status, request.OccurredAt);
                    }
                    await work.SaveChangesAsync(ct);
                }
            }
        }
        // The consumer may own the outer transaction; emit Operations booking/session invalidation only
        // so checkout UI refreshes session state even if Facility slot release fails or is a no-op.
        realtimeOutbox.AddSnapshotRequired(request.SiteId, request.OccurredAt, ["bookings"]);
        await work.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        await GateDeparture.ReleaseScannedSlotAsync(session, gateSlots, ct);
    }
}
