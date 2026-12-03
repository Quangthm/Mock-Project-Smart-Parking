using MediatR;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.Common.Interfaces.Services;
using SmartParking.OperationService.Application.Reservations;
using SmartParking.OperationService.Domain.Entities;

namespace SmartParking.OperationService.Application.Usecase.Appeals;

public sealed class GetDriverEligibleAppealTargetsQueryHandler(
    ICurrentActor actor,
    ISessionFineRepository fines,
    IParkingSessionRepository sessions,
    IFinancialAppealRepository appeals,
    IAppealPaymentClient paymentClient)
    : IRequestHandler<GetDriverEligibleAppealTargetsQuery, IReadOnlyList<EligibleAppealTargetDto>>
{
    public async Task<IReadOnlyList<EligibleAppealTargetDto>> Handle(
        GetDriverEligibleAppealTargetsQuery query,
        CancellationToken ct)
    {
        var (_, accountId) = AdmissionActor.RequireDriver(actor);
        var existingAppeals = await appeals.ListByDriverAsync(accountId, ct);
        var existingByKey = existingAppeals.ToDictionary(a => (a.TargetType, a.TargetId));

        var driverSessions = await sessions.ListByAccountAsync(accountId, ct);
        var sessionsById = driverSessions.ToDictionary(s => s.Id);
        var driverFines = await fines.ListByAccountAsync(accountId, ct);
        var settledOrders = await paymentClient.ListEligibleSettledOrdersAsync(accountId, ct);

        var targets = new List<EligibleAppealTargetDto>();

        // 1. Settled paid parking charges & paid checkout fines (AC-129)
        foreach (var order in settledOrders)
        {
            if (order.BaseParkingFee > 0 && order.RemainingRefundableAmount > 0)
            {
                existingByKey.TryGetValue((FinancialAppeal.TargetPaidParkingFee, order.OrderId), out var existing);
                targets.Add(new EligibleAppealTargetDto(
                    FinancialAppeal.TargetPaidParkingFee,
                    order.OrderId,
                    order.SiteId,
                    order.TenantId,
                    order.SessionId,
                    null,
                    order.OrderId,
                    order.CollectionId,
                    $"Paid parking fee ({order.PaidAmount:N0} {order.Currency})",
                    null,
                    order.BaseParkingFee,
                    order.RemainingRefundableAmount,
                    order.Currency,
                    order.OrderStatus,
                    order.PaidAt,
                    existing?.Id,
                    existing?.Status));
            }

            if (order.PenaltyFee > 0 && order.RemainingRefundableAmount > 0)
            {
                var matchedFine = driverFines.FirstOrDefault(f =>
                    f.SessionId == order.SessionId && f.Status == SessionFine.StatusPaid);
                var fineTargetId = matchedFine?.Id ?? order.OrderId;
                existingByKey.TryGetValue((FinancialAppeal.TargetPaidCheckoutFine, fineTargetId), out var existing);
                targets.Add(new EligibleAppealTargetDto(
                    FinancialAppeal.TargetPaidCheckoutFine,
                    fineTargetId,
                    order.SiteId,
                    order.TenantId,
                    order.SessionId,
                    matchedFine?.Id,
                    order.OrderId,
                    order.CollectionId,
                    matchedFine is not null
                        ? $"Paid fine {matchedFine.FineCode}: {matchedFine.Reason}"
                        : $"Paid checkout fine ({order.PenaltyFee:N0} {order.Currency})",
                    matchedFine?.FineCode,
                    matchedFine?.AdjustedAmount ?? order.PenaltyFee,
                    order.RemainingRefundableAmount,
                    order.Currency,
                    order.OrderStatus,
                    order.PaidAt,
                    existing?.Id,
                    existing?.Status));
            }
        }

        // 2. Officially issued unpaid fines on ongoing sessions (AC-130)
        foreach (var fine in driverFines)
        {
            if (!fine.IsOpenForAppealOrCheckout())
                continue;
            if (!sessionsById.TryGetValue(fine.SessionId, out var session) || session.ExitTime is not null)
                continue;

            existingByKey.TryGetValue((FinancialAppeal.TargetIssuedUnpaidFine, fine.Id), out var existing);
            targets.Add(new EligibleAppealTargetDto(
                FinancialAppeal.TargetIssuedUnpaidFine,
                fine.Id,
                fine.SiteId,
                fine.TenantId,
                fine.SessionId,
                fine.Id,
                session.CheckoutPaymentOrderId,
                null,
                $"Issued fine {fine.FineCode}: {fine.Reason}",
                fine.FineCode,
                fine.AdjustedAmount,
                0m,
                "VND",
                session.CheckoutPaidAt.HasValue ? "PAID" : "UNPAID",
                fine.IssuedAt,
                existing?.Id,
                existing?.Status));
        }

        return targets.OrderByDescending(t => t.OccurredAt).ToArray();
    }
}
