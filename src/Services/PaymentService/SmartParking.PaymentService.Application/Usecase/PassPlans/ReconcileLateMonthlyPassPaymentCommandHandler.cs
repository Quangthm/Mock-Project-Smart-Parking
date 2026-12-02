using MediatR;
using SmartParking.PaymentService.Application.Common.Interfaces.Persistence;
using SmartParking.PaymentService.Application.DTOs.PassPlans;
using SmartParking.PaymentService.Domain.Entities;
using SmartParking.PaymentService.Domain.Enums;
using SmartParking.PaymentService.Domain.Exceptions;

namespace SmartParking.PaymentService.Application.Usecase.PassPlans;

public sealed class ReconcileLateMonthlyPassPaymentCommandHandler(
    IPaymentOrderRepository orders,
    IPaymentTransactionRepository transactions,
    IRefundRequestRepository refunds,
    IUnitOfWork work) : IRequestHandler<ReconcileLateMonthlyPassPaymentCommand, ReconcileLateMonthlyPassPaymentResult>
{
    public async Task<ReconcileLateMonthlyPassPaymentResult> Handle(ReconcileLateMonthlyPassPaymentCommand command, CancellationToken ct)
    {
        var request = command.Request;
        var payment = await transactions.GetByIdAsync(request.PaymentTransactionId, ct)
            ?? throw new PaymentDomainException("TRANSACTION_NOT_FOUND", "The paid transaction was not found.");
        var order = await orders.GetByIdAsync(request.PaymentOrderId, ct)
            ?? throw new PaymentDomainException(PaymentDomainException.OrderNotFound, "The monthly pass order was not found.");
        if (payment.PaymentOrderId != order.Id || payment.TransactionType != TransactionType.PAYMENT ||
            payment.Status != PaymentStatus.SUCCESS || payment.Amount <= 0 ||
            order.ReferenceType != ReferenceType.MONTHLY_PASS || order.ReferenceId != request.SubscriptionId ||
            order.TenantId != request.TenantId || order.SiteId != request.SiteId || order.AccountId != request.AccountId ||
            order.OrderType != OrderType.MONTHLY_PASS_FEE)
            throw new PaymentDomainException("PASS_PAYMENT_MISMATCH", "The successful payment does not match the monthly pass order.");

        var reason = $"MONTHLY_PASS_LATE:{payment.Id:N}";
        var existing = (await refunds.GetByPaymentOrderIdAsync(order.Id, ct)).FirstOrDefault(x => x.Reason == reason);
        if (existing is not null)
            return new(existing.Id, payment.Id, existing.Amount, existing.Status);

        var now = DateTimeOffset.UtcNow;
        var refund = new RefundRequest
        {
            Id = Guid.NewGuid(), TenantId = order.TenantId, PaymentOrderId = order.Id,
            Amount = payment.Amount, Reason = reason, Status = "REFUND_REQUESTED", CreatedAt = now, UpdatedAt = now
        };
        var refundTransaction = new PaymentTransaction
        {
            Id = Guid.NewGuid(), TenantId = order.TenantId, PaymentOrderId = order.Id,
            Amount = payment.Amount, TransactionType = TransactionType.REFUND,
            PaymentMethod = payment.PaymentMethod, Status = PaymentStatus.PENDING, CreatedAt = now
        };
        await refunds.AddAsync(refund, ct);
        await transactions.AddAsync(refundTransaction, ct);
        await work.SaveChangesAsync(ct);
        return new(refund.Id, payment.Id, refund.Amount, refund.Status);
    }
}
