using Microsoft.EntityFrameworkCore;
using SmartParking.PaymentService.Application.Common.Interfaces.Persistence;
using SmartParking.PaymentService.Application.DTOs.ParkingRevenue;
using SmartParking.PaymentService.Domain.Entities;
using SmartParking.PaymentService.Domain.Enums;

namespace SmartParking.PaymentService.Persistence.Repositories;

public sealed class ParkingRevenueRepository(PaymentDbContext db) : IParkingRevenueRepository
{
    private const string ReservationCheckout = "checkout:reservation:";
    private const string WalkInCheckout = "checkout:parking_session:";

    public async Task<IReadOnlyList<ParkingRevenueCategory>> GetAsync(
        Guid tenantId, Guid siteId, DateTimeOffset? fromInclusive, DateTimeOffset? toInclusive, CancellationToken ct)
    {
        var orders = db.PaymentOrders.AsNoTracking().Where(order =>
            order.TenantId == tenantId && order.SiteId == siteId && !order.IsProvisioningFence &&
            (order.IdempotencyKey == null || !order.IdempotencyKey.EndsWith(":development-test-2000")) &&
            ((order.ReferenceType == ReferenceType.RESERVATION && order.OrderType == OrderType.RESERVATION_FEE &&
              (order.ReviewedCurrency == null || order.ReviewedCurrency == "VND")) ||
             (order.ReferenceType == ReferenceType.PARKING_SESSION &&
              (order.OrderType == OrderType.PARKING_FEE || order.OrderType == OrderType.OVERNIGHT_FEE))))
            .Select(order => new
            {
                order.Id,
                order.Status,
                order.FinalAmount,
                order.ReviewedMethod,
                // Operations writes these checkout keys from the session's reservation binding.
                Category = order.ReferenceType == ReferenceType.RESERVATION ||
                           (order.IdempotencyKey != null && order.IdempotencyKey.StartsWith(ReservationCheckout) &&
                            order.IdempotencyKey.Length == ReservationCheckout.Length + 32)
                    ? "RESERVATION"
                    : order.IdempotencyKey != null && order.IdempotencyKey.StartsWith(WalkInCheckout) &&
                      order.IdempotencyKey.Length == WalkInCheckout.Length + 32
                        ? "WALK_IN"
                        : "UNCLASSIFIED"
            });

        var collections = db.PaymentTransactions.AsNoTracking().Where(tx =>
            tx.TenantId == tenantId && tx.TransactionType == TransactionType.PAYMENT &&
            tx.Status == PaymentStatus.SUCCESS && tx.Amount > 0 && tx.PaidAt != null &&
            (tx.ProviderCollectionReference == null || !tx.ProviderCollectionReference.StartsWith("DEMO-")) &&
            (tx.GatewayTransactionId == null || !tx.GatewayTransactionId.StartsWith("DEMO-")));

        var periodCollections = collections.Where(tx =>
            (!fromInclusive.HasValue || tx.PaidAt >= fromInclusive) && (!toInclusive.HasValue || tx.PaidAt <= toInclusive));
        var collectionAmounts =
            from tx in periodCollections
            join order in orders on tx.PaymentOrderId equals order.Id
            select new
            {
                order.Category,
                Collected = tx.Amount,
                // Reviewed PayOS extra/late transfers are recorded as separate rows without a checkout link.
                Settled = (order.Status == PaymentOrderStatus.PAID || order.Status == PaymentOrderStatus.REFUNDED) &&
                    tx.Amount == order.FinalAmount && (order.ReviewedMethod == null || tx.GatewayTransactionId != null)
                    ? tx.Amount : 0m,
                PendingRefund = 0m,
                Refunded = 0m
            };

        // Parking refunds are completed by the refund-request lifecycle. Reservation reconciliation can
        // also write a pending refund transaction for the same request, which is not a second refund.
        var refunds = db.RefundRequests.AsNoTracking().Where(refund =>
            refund.TenantId == tenantId && refund.Amount > 0 &&
            (refund.Status == RefundRequest.StatusRequested || refund.Status == RefundRequest.StatusApproved ||
             refund.Status == RefundRequest.StatusSubmitted || refund.Status == RefundRequest.StatusCompleted) &&
            collections.Any(tx => tx.PaymentOrderId == refund.PaymentOrderId &&
                ((refund.SourceCollectionId ?? refund.CollectionId) == null ||
                 tx.Id == (refund.SourceCollectionId ?? refund.CollectionId))));

        var refundAmounts =
            from refund in refunds
            join order in orders on refund.PaymentOrderId equals order.Id
            let completed = refund.Status == RefundRequest.StatusCompleted
            let eventTime = completed ? refund.UpdatedAt : refund.CreatedAt
            where (!fromInclusive.HasValue || eventTime >= fromInclusive) && (!toInclusive.HasValue || eventTime <= toInclusive)
            select new
            {
                order.Category,
                Collected = 0m,
                Settled = 0m,
                PendingRefund = completed ? 0m : refund.Amount,
                Refunded = completed ? refund.Amount : 0m
            };

        // One database statement keeps collection and refund figures on the same snapshot.
        var totals = await collectionAmounts.Concat(refundAmounts)
            .GroupBy(row => row.Category)
            .Select(group => new ParkingRevenueCategory(
                group.Key,
                group.Sum(row => row.Collected),
                group.Sum(row => row.Settled),
                group.Sum(row => row.PendingRefund),
                group.Sum(row => row.Refunded)))
            .ToListAsync(ct);

        return new[] { "RESERVATION", "WALK_IN", "UNCLASSIFIED" }
            .Select(category => totals.Find(row => row.Category == category)
                ?? new ParkingRevenueCategory(category, 0m, 0m, 0m, 0m))
            .ToArray();
    }
}
