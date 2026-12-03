using MediatR;
using SmartParking.PaymentService.Application.Common.Interfaces.Persistence;
using SmartParking.PaymentService.Domain.Enums;
using SmartParking.PaymentService.Domain.Exceptions;

namespace SmartParking.PaymentService.Application.Reservations;

public sealed class ReadReservationRefundStatusHandler(
    IPaymentOrderRepository orders,
    IPaymentTransactionRepository transactions,
    IRefundRequestRepository refunds) : IRequestHandler<ReadReservationRefundStatusQuery, ReservationRefundStatusView>
{
    public async Task<ReservationRefundStatusView> Handle(ReadReservationRefundStatusQuery query, CancellationToken ct)
    {
        if (query.AccountId == Guid.Empty)
            throw new PaymentDomainException("FORBIDDEN", "Driver access is required.");
        if (query.ReservationId == Guid.Empty)
            throw new ArgumentException("ReservationId is required.", nameof(query));

        var order = await orders.FindOwnCheckoutAsync(query.AccountId, query.ReservationId, null, ct);
        if (order is null)
            throw new PaymentDomainException(PaymentDomainException.OrderNotFound,
                $"Payment order for reservation '{query.ReservationId}' was not found.");

        var orderTransactions = await transactions.GetByOrderIdAsync(order.Id, ct);
        var orderRefunds = await refunds.GetByPaymentOrderIdAsync(order.Id, ct);

        var verifiedCollectedAmount = orderTransactions
            .Where(t => t.TransactionType == TransactionType.PAYMENT && t.HasVerifiedProviderCollection())
            .Sum(t => t.Amount);

        var latestRefund = orderRefunds
            .OrderByDescending(r => r.CreatedAt)
            .ThenByDescending(r => r.Id)
            .FirstOrDefault();

        var hasUnknownTransaction = orderTransactions.Any(t => t.Status == PaymentStatus.UNKNOWN);
        var hasFailedRefundTx = orderTransactions.Any(t =>
            t.TransactionType == TransactionType.REFUND && t.Status == PaymentStatus.FAILED);

        string refundOutcome;
        string? reconciliationNote = null;

        if (hasUnknownTransaction)
        {
            refundOutcome = "UNKNOWN";
            reconciliationNote = "Payment or refund outcome is pending provider reconciliation and cannot be resolved automatically.";
        }
        else if (latestRefund is not null)
        {
            refundOutcome = latestRefund.Status switch
            {
                "REFUND_COMPLETED" => "COMPLETED",
                "REFUND_REQUESTED" or "REFUND_APPROVED" or "REFUND_SUBMITTED" => "REFUND_PENDING",
                "REJECTED" => "FAILED",
                _ => "UNKNOWN"
            };
            if (refundOutcome == "UNKNOWN")
                reconciliationNote = $"Unrecognized refund status '{latestRefund.Status}' requires reconciliation.";
        }
        else if (hasFailedRefundTx)
        {
            refundOutcome = "FAILED";
        }
        else
        {
            refundOutcome = "NONE";
        }

        return new ReservationRefundStatusView(
            query.ReservationId,
            order.Id,
            refundOutcome,
            verifiedCollectedAmount,
            latestRefund?.Id,
            latestRefund?.Amount,
            order.ReviewedCurrency ?? "VND",
            latestRefund?.Reason,
            latestRefund?.UpdatedAt ?? order.UpdatedAt,
            reconciliationNote);
    }
}
