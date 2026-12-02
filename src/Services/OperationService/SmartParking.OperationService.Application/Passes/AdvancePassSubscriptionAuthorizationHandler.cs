using MediatR;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.Reservations;
using SmartParking.OperationService.Domain.PassPlans;
using SmartParking.Contracts.AccountAccess;
using SmartParking.OperationService.Application.Common.Models.Exceptions;

namespace SmartParking.OperationService.Application.Passes;

public sealed class AdvancePassSubscriptionAuthorizationHandler(
    IPassSubscriptionRequestRepository requests,
    IUnitOfWork work,
    IAccountAccessRequester access,
    IPassPaymentOrderOwner paymentOrders,
    TimeProvider clock) : IRequestHandler<AdvancePassSubscriptionAuthorizationCommand>
{
    public async Task Handle(AdvancePassSubscriptionAuthorizationCommand command, CancellationToken ct)
    {
        await using var transaction = await work.BeginTransactionAsync(ct);
        var request = await requests.LockAsync(command.RequestId, ct);
        if (request is null) return;
        var now = clock.GetUtcNow();
        if (request.ExpirePaymentOrder(now))
        {
            await work.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return;
        }
        if (request.State == "PENDING_AUTHORIZATION" && request.Advance(now))
            await access.RequestAsync(new AccountAccessRequestV1(request.Id, request.AttemptId,
                request.AttemptNumber, request.UserId, request.AccountId, "driver", "SUBSCRIBE_MONTHLY_PASS",
                request.AdmittedAt, request.AttemptDeadline, request.OverallDeadline), ct);
        else if (request.State == "PENDING_ORDER" && request.NextActionAt <= now)
        {
            if (request.FailOrderIfExpired(now))
            {
                await work.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
                return;
            }
            try
            {
                var order = await paymentOrders.CreateMonthlyPassOrderAsync(new PassPaymentOrderRequest(
                    request.Id, request.TenantId, request.SiteId, request.AccountId, request.LicensePlate,
                    request.Amount, request.Currency, request.PaymentHoldMinutes, request.DemoPurchase,
                    $"PASS-SUB-{request.Id:N}"), ct);
                request.RecordPaymentOrder(order.OrderId, order.ExpiresAt);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (ReservationGateException error)
            {
                request.RecordOrderFailure(now.AddSeconds(2), error.Code);
            }
            catch (Exception)
            {
                request.RecordOrderFailure(now.AddSeconds(2), "PAYMENT_ORDER_TEMPORARILY_UNAVAILABLE");
            }
        }
        await work.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }
}
