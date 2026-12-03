using SmartParking.PaymentService.Application.Reservations;
using SmartParking.PaymentService.Domain.Entities;
using SmartParking.PaymentService.Domain.Enums;
using SmartParking.PaymentService.Domain.Exceptions;
using SmartParking.PaymentService.Tests.TestDoubles;

namespace SmartParking.PaymentService.Tests.Reservations;

public sealed class ReadReservationRefundStatusTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);

    private static (ReadReservationRefundStatusHandler Handler, FakePaymentOrderRepository Orders,
        FakePaymentTransactionRepository Txs, FakeRefundRequestRepository Refunds, PaymentOrder Order) Setup()
    {
        var orders = new FakePaymentOrderRepository();
        var txs = new FakePaymentTransactionRepository();
        var refunds = new FakeRefundRequestRepository();
        var accountId = Guid.NewGuid();
        var reservationId = Guid.NewGuid();
        var order = new PaymentOrder
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            SiteId = Guid.NewGuid(),
            AccountId = accountId,
            OrderCode = "123456",
            ReferenceType = ReferenceType.RESERVATION,
            ReferenceId = reservationId,
            ReviewedMethod = "PAYOS",
            ReviewedCurrency = "VND",
            Amount = 50_000m,
            FinalAmount = 50_000m,
            Status = PaymentOrderStatus.PAID,
            CreatedAt = Now,
            UpdatedAt = Now
        };
        orders.Orders.Add(order);
        return (new ReadReservationRefundStatusHandler(orders, txs, refunds), orders, txs, refunds, order);
    }

    [Fact]
    public async Task ReturnsNoneWhenPaidWithNoRefundRequests()
    {
        var (handler, _, txs, _, order) = Setup();
        var tx = new PaymentTransaction
        {
            Id = Guid.NewGuid(),
            PaymentOrderId = order.Id,
            TenantId = order.TenantId,
            TransactionType = TransactionType.PAYMENT,
            PaymentMethod = PaymentMethod.PAYOS,
            CreatedAt = Now
        };
        tx.RecordVerifiedProviderCollection("BANK-REF-1", 50_000m, Now, Now);
        txs.Transactions.Add(tx);

        var result = await handler.Handle(new(order.AccountId!.Value, order.ReferenceId), CancellationToken.None);
        Assert.Equal("NONE", result.RefundOutcome);
        Assert.Equal(50_000m, result.VerifiedCollectedAmount);
        Assert.Null(result.RefundRequestId);
    }

    [Theory]
    [InlineData("REFUND_REQUESTED", "REFUND_PENDING")]
    [InlineData("REFUND_APPROVED", "REFUND_PENDING")]
    [InlineData("REFUND_SUBMITTED", "REFUND_PENDING")]
    [InlineData("REFUND_COMPLETED", "COMPLETED")]
    [InlineData("REJECTED", "FAILED")]
    public async Task MapsRefundRequestStatusIndependently(string dbStatus, string expectedOutcome)
    {
        var (handler, _, txs, refunds, order) = Setup();
        var collection = new PaymentTransaction
        {
            Id = Guid.NewGuid(),
            PaymentOrderId = order.Id,
            TenantId = order.TenantId,
            TransactionType = TransactionType.PAYMENT,
            PaymentMethod = PaymentMethod.PAYOS,
            CreatedAt = Now
        };
        collection.RecordVerifiedProviderCollection("BANK-REF-2", 50_000m, Now, Now);
        txs.Transactions.Add(collection);
        refunds.RefundRequests.Add(new RefundRequest
        {
            Id = Guid.NewGuid(),
            TenantId = order.TenantId,
            PaymentOrderId = order.Id,
            CollectionId = collection.Id,
            Amount = 50_000m,
            Reason = "VOLUNTARY_CANCELLATION",
            Status = dbStatus,
            CreatedAt = Now,
            UpdatedAt = Now.AddMinutes(1)
        });

        var result = await handler.Handle(new(order.AccountId!.Value, order.ReferenceId), CancellationToken.None);
        Assert.Equal(expectedOutcome, result.RefundOutcome);
        Assert.Equal(50_000m, result.RefundAmount);
        Assert.Equal("VOLUNTARY_CANCELLATION", result.Reason);
    }

    [Fact]
    public async Task UnknownMoneyRemainsUnknownAndIsNeverSilentlyResolved()
    {
        var (handler, _, txs, _, order) = Setup();
        txs.Transactions.Add(new PaymentTransaction
        {
            Id = Guid.NewGuid(),
            PaymentOrderId = order.Id,
            TenantId = order.TenantId,
            TransactionType = TransactionType.PAYMENT,
            PaymentMethod = PaymentMethod.PAYOS,
            Amount = 50_000m,
            Status = PaymentStatus.UNKNOWN,
            CreatedAt = Now
        });

        var result = await handler.Handle(new(order.AccountId!.Value, order.ReferenceId), CancellationToken.None);
        Assert.Equal("UNKNOWN", result.RefundOutcome);
        Assert.Equal(0m, result.VerifiedCollectedAmount);
        Assert.NotNull(result.ReconciliationNote);
    }

    [Fact]
    public async Task RejectsCrossAccountAndEmptyActor()
    {
        var (handler, _, _, _, order) = Setup();

        var forbidden = await Assert.ThrowsAsync<PaymentDomainException>(() =>
            handler.Handle(new(Guid.Empty, order.ReferenceId), CancellationToken.None));
        Assert.Equal("FORBIDDEN", forbidden.Code);

        var notFound = await Assert.ThrowsAsync<PaymentDomainException>(() =>
            handler.Handle(new(Guid.NewGuid(), order.ReferenceId), CancellationToken.None));
        Assert.Equal(PaymentDomainException.OrderNotFound, notFound.Code);
    }
}
