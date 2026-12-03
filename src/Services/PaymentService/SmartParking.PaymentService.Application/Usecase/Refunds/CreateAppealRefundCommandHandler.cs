using MediatR;
using SmartParking.PaymentService.Application.Common.Interfaces.Persistence;
using SmartParking.PaymentService.Application.Common.Interfaces.Services;
using SmartParking.PaymentService.Application.DTOs.Refunds;
using SmartParking.PaymentService.Domain.Entities;
using SmartParking.PaymentService.Domain.Enums;
using SmartParking.PaymentService.Domain.Exceptions;

namespace SmartParking.PaymentService.Application.Usecase.Refunds;

public sealed class CreateAppealRefundCommandHandler(
    IPaymentOrderRepository orders,
    IPaymentTransactionRepository transactions,
    IRefundRequestRepository refunds,
    IRefundNotificationPublisher publisher,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CreateAppealRefundCommand, AppealRefundResultDto>
{
    public async Task<AppealRefundResultDto> Handle(CreateAppealRefundCommand command, CancellationToken ct)
    {
        var req = command.Request;
        var key = req.IdempotencyKey.Trim();

        var existingByKey = await refunds.FindByIdempotencyKeyAsync(key, ct);
        if (existingByKey is not null)
        {
            if (existingByKey.PaymentOrderId != req.PaymentOrderId || existingByKey.Amount != req.Amount)
                throw new PaymentDomainException("IDEMPOTENCY_PAYLOAD_MISMATCH", "Refund idempotency key was reused with different payload.");

            return new AppealRefundResultDto(
                existingByKey.Id,
                existingByKey.PaymentOrderId,
                existingByKey.Status,
                existingByKey.Amount,
                existingByKey.CreatedAt,
                IsReplayed: true);
        }

        var order = await orders.GetByIdAsync(req.PaymentOrderId, ct)
            ?? throw new PaymentDomainException(PaymentDomainException.OrderNotFound, $"PaymentOrder '{req.PaymentOrderId}' not found.");

        if (order.TenantId != req.TenantId || (order.AccountId.HasValue && order.AccountId != req.DriverAccountId))
            throw new PaymentDomainException("ORDER_SCOPE_MISMATCH", "Order ownership or tenant scope does not match the appeal.");

        var tx = await transactions.GetByIdAsync(req.CollectionId, ct)
            ?? throw new PaymentDomainException("TRANSACTION_NOT_FOUND", $"Transaction '{req.CollectionId}' not found.");

        if (tx.PaymentOrderId != order.Id)
            throw new PaymentDomainException("ORDER_SCOPE_MISMATCH", "Transaction does not belong to the specified order.");

        // Forbid speculative refunds when money was never verified settled (AC-134 / AC-135).
        if (tx.Status != PaymentStatus.SUCCESS || order.Status != PaymentOrderStatus.PAID)
            throw new PaymentDomainException("TRANSACTION_NOT_SETTLED", "Refunds require a verified settled payment transaction.");

        return await unitOfWork.WithLocksAsync([order.Id], async () =>
        {
            var replayed = await refunds.FindByIdempotencyKeyAsync(key, ct);
            if (replayed is not null)
            {
                if (replayed.PaymentOrderId != req.PaymentOrderId || replayed.Amount != req.Amount)
                    throw new PaymentDomainException("IDEMPOTENCY_PAYLOAD_MISMATCH", "Refund idempotency key was reused with different payload.");

                return new AppealRefundResultDto(
                    replayed.Id,
                    replayed.PaymentOrderId,
                    replayed.Status,
                    replayed.Amount,
                    replayed.CreatedAt,
                    IsReplayed: true);
            }

            var existingForOrder = await refunds.GetByPaymentOrderIdAsync(order.Id, ct);
            var alreadyAllocated = existingForOrder
                .Where(r => !string.Equals(r.Status, RefundRequest.StatusRejected, StringComparison.OrdinalIgnoreCase))
                .Sum(r => r.Amount);

            var settledTotal = order.Transactions
                .Where(t => t.Status == PaymentStatus.SUCCESS)
                .Sum(t => t.Amount);
            if (settledTotal <= 0)
                settledTotal = tx.Amount;

            var remainingRefundable = Math.Max(0m, settledTotal - alreadyAllocated);
            if (req.Amount > remainingRefundable)
            {
                throw new PaymentDomainException(
                    "REFUND_BALANCE_EXCEEDED",
                    $"Requested refund amount ({req.Amount:N0}) exceeds remaining refundable collected balance ({remainingRefundable:N0}).");
            }

            var now = DateTimeOffset.UtcNow;
            var refund = RefundRequest.ForAppealRefund(
                order.TenantId,
                order.Id,
                tx.Id,
                req.AppealId,
                req.Amount,
                req.ReasonCode,
                req.Reason,
                req.EvidenceUrl,
                key,
                now);

            await refunds.AddAsync(refund, ct);
            await unitOfWork.SaveChangesAsync(ct);

            await publisher.PublishRefundStatusChangedAsync(
                refund.Id,
                refund.TenantId,
                refund.PaymentOrderId,
                refund.SourceReferenceType,
                refund.SourceReferenceId,
                refund.Status,
                refund.Amount,
                order.AccountId,
                now,
                ct);

            return new AppealRefundResultDto(refund.Id, refund.PaymentOrderId, refund.Status, refund.Amount, refund.CreatedAt);
        }, ct);
    }
}
