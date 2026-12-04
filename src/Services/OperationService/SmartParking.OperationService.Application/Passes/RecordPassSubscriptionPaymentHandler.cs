using System.Text.Json;
using MediatR;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Domain.PassPlans;

namespace SmartParking.OperationService.Application.Passes;

public sealed class RecordPassSubscriptionPaymentHandler(
    IPassSubscriptionRequestRepository requests,
    IPassLatePaymentReconciler latePayments,
    IUnitOfWork work,
    TimeProvider clock) : IRequestHandler<RecordPassSubscriptionPaymentCommand>
{
    public async Task Handle(RecordPassSubscriptionPaymentCommand command, CancellationToken ct)
    {
        if (!string.Equals(command.ReferenceType, "MONTHLY_PASS", StringComparison.OrdinalIgnoreCase) ||
            command.AccountId is not { } accountId || accountId == Guid.Empty) return;
        var observed = await requests.FindOwnAsync(accountId, command.ReferenceId, ct);
        if (observed is null || observed.TenantId != command.TenantId || observed.SiteId != command.SiteId)
            return;
        await using var transaction = await work.BeginTransactionAsync(ct);
        await requests.LockVehicleAsync(observed.TenantId, observed.SiteId, observed.LicensePlate, ct);
        var request = await requests.LockAsync(command.ReferenceId, ct);
        if (request is null || (request.State is "ACTIVE" or "REFUND_REQUESTED") &&
            request.PaymentEventId == command.EventId && request.PaymentTransactionId == command.PaymentTransactionId)
            return;
        if (request.State is not ("PENDING_PAYMENT" or "EXPIRED") || request.PaymentOrderId != command.PaymentOrderId ||
            request.TenantId != command.TenantId || request.SiteId != command.SiteId ||
            request.AccountId != command.AccountId)
            return;

        var paymentMismatch = request.Amount != command.Amount ||
            !string.Equals(request.Currency, command.Currency, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(request.LicensePlate, command.PlateNumber, StringComparison.OrdinalIgnoreCase);
        if (paymentMismatch)
        {
            await latePayments.RequestRefundAsync(new PassLatePayment(request.Id, command.PaymentOrderId,
                command.PaymentTransactionId, request.TenantId, request.SiteId, request.AccountId), ct);
            if (request.RecordLatePaymentReconciliation(command.EventId, command.PaymentTransactionId, "PAYMENT_MISMATCH"))
            {
                await work.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
            }
            return;
        }

        var snapshot = JsonSerializer.Deserialize<PassPlanSnapshot>(request.PlanSnapshotJson)
            ?? throw new JsonException("The pass plan snapshot is missing.");
        var timeZoneId = snapshot.TimeZoneId;
        if (string.IsNullOrWhiteSpace(timeZoneId))
            throw new JsonException("The pass plan snapshot time zone is missing.");
        var activatedAt = clock.GetUtcNow();
        if (request.PaymentOrderExpiresAt is null) return;
        if (request.State == "EXPIRED" || command.PaidAt >= request.PaymentOrderExpiresAt || activatedAt >= request.PaymentOrderExpiresAt)
        {
            await latePayments.RequestRefundAsync(new PassLatePayment(request.Id, command.PaymentOrderId,
                command.PaymentTransactionId, request.TenantId, request.SiteId, request.AccountId), ct);
            if (request.RecordLatePaymentReconciliation(command.EventId, command.PaymentTransactionId))
            {
                await work.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
            }
            return;
        }
        var expiresAt = MonthlyPassPeriod.End(activatedAt, timeZoneId);
        if (!request.Activate(command.EventId, command.PaymentTransactionId, activatedAt, expiresAt, command.PaidAt))
            return;

        requests.AddSubscribedVehicle(new SubscribedVehicleRecord(request.Id, request.TenantId,
            request.SiteId, request.LicensePlate, request.VehicleType, command.PaymentTransactionId,
            request.ActiveAt!.Value, request.ExpireAt!.Value));
        await work.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }
}
