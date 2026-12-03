using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SmartParking.PaymentService.Application.DTOs.ParkingRevenue;
using SmartParking.PaymentService.Domain.Entities;
using SmartParking.PaymentService.Domain.Enums;
using SmartParking.PaymentService.Persistence;
using SmartParking.PaymentService.Persistence.Repositories;

namespace SmartParking.PaymentService.Tests.Persistence;

public sealed class ParkingRevenueRepositoryTests
{
    [Fact]
    public async Task ReportQueryTranslatesWithPostgreSqlProviderBeforeOpeningDatabase()
    {
        var stop = new StopBeforeConnecting();
        await using var db = new PaymentDbContext(new DbContextOptionsBuilder<PaymentDbContext>()
            .UseNpgsql("Host=localhost;Database=unused")
            .AddInterceptors(stop).Options);
        var boundary = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new ParkingRevenueRepository(db).GetAsync(Guid.NewGuid(), Guid.NewGuid(), boundary, boundary, default));

        Assert.Same(stop.Stop, exception);
    }

    [Fact]
    public async Task ReportsActualReceiptsByCategoryAndAttributesRefundsToTheirOwnPeriod()
    {
        await using var db = new PaymentDbContext(new DbContextOptionsBuilder<PaymentDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var tenant = Guid.NewGuid();
        var site = Guid.NewGuid();
        var collectedAt = new DateTimeOffset(2026, 11, 30, 16, 59, 59, TimeSpan.Zero);
        var refundAt = collectedAt.AddDays(1);
        var reservation = Order(tenant, site, OrderType.RESERVATION_FEE, ReferenceType.RESERVATION, null, 40_000);
        var checkout = Order(tenant, site, OrderType.PARKING_FEE, ReferenceType.PARKING_SESSION,
            $"checkout:reservation:{reservation.ReferenceId:N}", 20_000);
        checkout.Amount = 60_000;
        checkout.DepositDeducted = 40_000;
        var walkIn = Order(tenant, site, OrderType.PARKING_FEE, ReferenceType.PARKING_SESSION, "checkout:parking_session:", 12_000);
        walkIn.IdempotencyKey += walkIn.ReferenceId.ToString("N");
        var old = Order(tenant, site, OrderType.PARKING_FEE, ReferenceType.PARKING_SESSION, null, 3_000);
        var otherSite = Order(tenant, Guid.NewGuid(), OrderType.PARKING_FEE, ReferenceType.PARKING_SESSION, null, 700);
        var otherTenant = Order(Guid.NewGuid(), site, OrderType.RESERVATION_FEE, ReferenceType.RESERVATION, null, 800);
        var monthly = Order(tenant, site, OrderType.MONTHLY_PASS_FEE, ReferenceType.MONTHLY_PASS, null, 900);
        var demo = Order(tenant, site, OrderType.RESERVATION_FEE, ReferenceType.RESERVATION, null, 1000);
        db.PaymentOrders.AddRange(reservation, checkout, walkIn, old, otherSite, otherTenant, monthly, demo);

        var depositTx = Collection(reservation, collectedAt);
        var demoTx = Collection(demo, collectedAt);
        demoTx.GatewayTransactionId = "DEMO-reference";
        var pendingTx = Collection(reservation, collectedAt);
        pendingTx.Status = PaymentStatus.PENDING;
        var unknownTx = Collection(reservation, collectedAt);
        unknownTx.Status = PaymentStatus.UNKNOWN;
        db.PaymentTransactions.AddRange(depositTx, Collection(checkout, collectedAt, PaymentMethod.CASH),
            Collection(walkIn, collectedAt), Collection(old, collectedAt), Collection(otherSite, collectedAt),
            Collection(otherTenant, collectedAt), Collection(monthly, collectedAt), demoTx, pendingTx, unknownTx);
        var completed = Refund(depositTx, 6_000, RefundRequest.StatusCompleted, collectedAt, refundAt);
        db.RefundRequests.AddRange(completed, Refund(depositTx, 2_000, RefundRequest.StatusSubmitted, collectedAt, collectedAt),
            Refund(demoTx, 1_000, RefundRequest.StatusCompleted, collectedAt, refundAt));
        db.PaymentTransactions.Add(new PaymentTransaction
        {
            Id = Guid.NewGuid(), TenantId = tenant, PaymentOrderId = reservation.Id, Amount = completed.Amount,
            TransactionType = TransactionType.REFUND, Status = PaymentStatus.PENDING, CreatedAt = collectedAt
        });
        await db.SaveChangesAsync();

        var repository = new ParkingRevenueRepository(db);
        var collected = await repository.GetAsync(tenant, site, collectedAt, collectedAt, default);
        Assert.Equal(new ParkingRevenueCategory("RESERVATION", 60_000, 60_000, 2_000, 0), collected[0]);
        Assert.Equal(new ParkingRevenueCategory("WALK_IN", 12_000, 12_000, 0, 0), collected[1]);
        Assert.Equal(new ParkingRevenueCategory("UNCLASSIFIED", 3_000, 3_000, 0, 0), collected[2]);

        var refunded = await repository.GetAsync(tenant, site, refundAt, refundAt, default);
        Assert.Equal(new ParkingRevenueCategory("RESERVATION", 0, 0, 0, 6_000), refunded[0]);
        Assert.Equal(new ParkingRevenueCategory("WALK_IN", 0, 0, 0, 0), refunded[1]);
    }

    [Fact]
    public async Task ExtraAndLateReviewedPayOsReceiptsDoNotBecomeSettledCharges()
    {
        await using var db = new PaymentDbContext(new DbContextOptionsBuilder<PaymentDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var now = DateTimeOffset.UtcNow;
        var tenant = Guid.NewGuid();
        var site = Guid.NewGuid();
        var paid = Order(tenant, site, OrderType.RESERVATION_FEE, ReferenceType.RESERVATION, null, 40_000, "PAYOS");
        var cancelled = Order(tenant, site, OrderType.RESERVATION_FEE, ReferenceType.RESERVATION, null, 10_000, "PAYOS");
        cancelled.Status = PaymentOrderStatus.CANCELLED;
        var primary = Collection(paid, now);
        primary.GatewayTransactionId = "link-id";
        var extra = Collection(paid, now);
        var late = Collection(cancelled, now);
        db.PaymentOrders.AddRange(paid, cancelled);
        db.PaymentTransactions.AddRange(primary, extra, late);
        await db.SaveChangesAsync();

        var rows = await new ParkingRevenueRepository(db).GetAsync(tenant, site, null, null, default);
        Assert.Equal(new ParkingRevenueCategory("RESERVATION", 90_000, 40_000, 0, 0), rows[0]);
    }

    private static PaymentOrder Order(Guid tenant, Guid site, OrderType type, ReferenceType reference,
        string? key, decimal due, string? reviewedMethod = null) => new()
    {
        Id = Guid.NewGuid(), TenantId = tenant, SiteId = site, ReferenceId = Guid.NewGuid(),
        OrderCode = Guid.NewGuid().ToString("N"), OrderType = type, ReferenceType = reference,
        IdempotencyKey = key, Status = PaymentOrderStatus.PAID, FinalAmount = due, ReviewedMethod = reviewedMethod
    };

    private static PaymentTransaction Collection(PaymentOrder order, DateTimeOffset time, PaymentMethod method = PaymentMethod.PAYOS) => new()
    {
        Id = Guid.NewGuid(), TenantId = order.TenantId, PaymentOrderId = order.Id,
        PaymentMethod = method, Amount = order.FinalAmount, Status = PaymentStatus.SUCCESS, PaidAt = time, CreatedAt = time
    };

    private static RefundRequest Refund(PaymentTransaction tx, decimal amount, string status,
        DateTimeOffset created, DateTimeOffset updated) => new()
    {
        TenantId = tx.TenantId, PaymentOrderId = tx.PaymentOrderId, SourceCollectionId = tx.Id,
        Amount = amount, Status = status, CreatedAt = created, UpdatedAt = updated
    };

    private sealed class StopBeforeConnecting : DbConnectionInterceptor
    {
        public InvalidOperationException Stop { get; } = new("SQL translated; real database connection is intentionally blocked.");

        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(
            DbConnection connection, ConnectionEventData eventData, InterceptionResult result,
            CancellationToken cancellationToken = default) => throw Stop;
    }
}
