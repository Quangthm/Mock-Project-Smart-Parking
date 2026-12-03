using MediatR;
using SmartParking.PaymentService.Application.Common.Interfaces.Persistence;
using SmartParking.PaymentService.Application.DTOs.Refunds;
using SmartParking.PaymentService.Domain.Entities;
using SmartParking.PaymentService.Domain.Enums;

namespace SmartParking.PaymentService.Application.Usecase.Refunds;

public sealed class GetEligibleSettledOrdersForAppealQueryHandler(
    IPaymentOrderRepository orders,
    IRefundRequestRepository refunds)
    : IRequestHandler<GetEligibleSettledOrdersForAppealQuery, IReadOnlyList<SettledOrderForAppealDto>>
{
    public async Task<IReadOnlyList<SettledOrderForAppealDto>> Handle(
        GetEligibleSettledOrdersForAppealQuery query,
        CancellationToken ct)
    {
        var settledOrders = await orders.ListSettledParkingOrdersByAccountAsync(query.DriverAccountId, ct);
        if (settledOrders.Count == 0)
            return [];

        var results = new List<SettledOrderForAppealDto>(settledOrders.Count);
        foreach (var order in settledOrders)
        {
            var successTx = order.Transactions
                .Where(t => t.Status == PaymentStatus.SUCCESS)
                .OrderByDescending(t => t.PaidAt ?? t.CreatedAt)
                .FirstOrDefault();
            if (successTx is null)
                continue;

            var existingRefunds = await refunds.GetByPaymentOrderIdAsync(order.Id, ct);
            var allocated = existingRefunds
                .Where(r => !string.Equals(r.Status, RefundRequest.StatusRejected, StringComparison.OrdinalIgnoreCase))
                .Sum(r => r.Amount);

            var settledAmount = order.Transactions.Where(t => t.Status == PaymentStatus.SUCCESS).Sum(t => t.Amount);
            var remaining = Math.Max(0m, settledAmount - allocated);
            var baseFee = order.Invoice?.BaseParkingFee ?? order.Amount;
            var penaltyFee = order.Invoice?.OverstayPenaltyFee ?? 0m;

            results.Add(new SettledOrderForAppealDto(
                order.Id,
                order.TenantId,
                order.SiteId,
                order.ReferenceId,
                successTx.Id,
                baseFee,
                penaltyFee,
                settledAmount,
                remaining,
                "VND",
                successTx.PaidAt ?? order.UpdatedAt,
                order.Status?.ToString() ?? "PAID"));
        }

        return results;
    }
}
