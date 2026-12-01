using SmartParking.PaymentService.Application.Common.Interfaces;
using SmartParking.PaymentService.Application.Common.Interfaces.Persistence;
using SmartParking.PaymentService.Application.Common.Interfaces.Ports;
using SmartParking.PaymentService.Application.DTOs.Invoices;
using SmartParking.PaymentService.Domain.Entities;

namespace SmartParking.PaymentService.Tests.TestDoubles;

public class FakePaymentOrderRepository : IPaymentOrderRepository
{
    public readonly List<PaymentOrder> Orders = new();

    public Task<PaymentOrder?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Orders.FirstOrDefault(x => x.Id == id && !x.IsProvisioningFence));
    }

    public Task<PaymentOrder?> GetByOrderCodeAsync(string orderCode, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Orders.FirstOrDefault(x => x.OrderCode == orderCode && !x.IsProvisioningFence));
    }

    public Task<PaymentOrder?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Orders.FirstOrDefault(x => x.IdempotencyKey == idempotencyKey));
    }

    public Task<PaymentOrder?> FindOwnCheckoutAsync(Guid accountId, Guid? reservationId, Guid? orderId, CancellationToken ct) =>
        Task.FromResult(Orders.SingleOrDefault(o => o.AccountId == accountId &&
            (reservationId.HasValue ? o.ReferenceId == reservationId && o.ReviewedMethod != null : o.Id == orderId && !o.IsProvisioningFence)));

    public Task AddAsync(PaymentOrder order, CancellationToken cancellationToken = default)
    {
        Orders.Add(order);
        return Task.CompletedTask;
    }

    public Task<Guid?> FindReviewedOrderIdAsync(string orderCode, CancellationToken ct) =>
        Task.FromResult(Orders.SingleOrDefault(o => o.OrderCode == orderCode && o.ReviewedMethod != null && !o.IsProvisioningFence)?.Id);

    public Task<bool> HasReviewedReservationAsync(Guid reservationId, CancellationToken ct) =>
        Task.FromResult(Orders.Any(o => o.ReferenceId == reservationId && o.ReviewedMethod != null));

    public Task<IReadOnlyList<PaymentOrder>> ListSettledParkingOrdersByAccountAsync(Guid accountId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PaymentOrder>>(Orders.Where(o =>
            o.AccountId == accountId && !o.IsProvisioningFence &&
            o.ReferenceType == global::SmartParking.PaymentService.Domain.Enums.ReferenceType.PARKING_SESSION &&
            o.Status == global::SmartParking.PaymentService.Domain.Enums.PaymentOrderStatus.PAID).ToList());

    public void Update(PaymentOrder order)
    {
        var idx = Orders.FindIndex(x => x.Id == order.Id);
        if (idx >= 0) Orders[idx] = order;
        else Orders.Add(order);
    }
}
