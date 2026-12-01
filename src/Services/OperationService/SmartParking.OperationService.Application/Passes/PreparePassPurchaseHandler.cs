using MediatR;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using SmartParking.Contracts.AccountAccess;
using SmartParking.OperationService.Application.Common.Models.Exceptions;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.PassPlans.DTOs;
using SmartParking.OperationService.Application.PassPlans.Ports;
using SmartParking.OperationService.Application.Reservations;
using SmartParking.OperationService.Domain.PassPlans;

namespace SmartParking.OperationService.Application.Passes;

public sealed class PreparePassPurchaseHandler(
    SmartParking.OperationService.Application.PassPlans.Ports.IPassPlanSnapshotService plans,
    IPassFinancialTermsOwner financialTerms,
    IPassVehicleOwner vehicles,
    IPassPlanRepository passPlans,
    IPassSubscriptionRequestRepository requests,
    ICurrentActor actor,
    IAccountAccessRequester access,
    IUnitOfWork work,
    TimeProvider clock) : IRequestHandler<PreparePassPurchaseCommand, PreparePassPurchaseResult>
{
    public async Task<PreparePassPurchaseResult> Handle(PreparePassPurchaseCommand command, CancellationToken ct)
    {
        var (userId, accountId) = AdmissionActor.RequireDriver(actor);
        var binding = await vehicles.ResolveForPassAsync(accountId, command.VehicleId, ct);
        if (binding.State != "ACTIVE" || binding.AccountId != accountId || binding.VehicleId != command.VehicleId ||
            binding.Revision is null or <= 0 || string.IsNullOrWhiteSpace(binding.CanonicalPlate) ||
            binding.VehicleType != command.VehicleType ||
            SmartParking.OperationService.Domain.GateRules.NormalizePlate(binding.CanonicalPlate) != binding.CanonicalPlate)
            throw new ReservationGateException(422, "VEHICLE_NOT_ELIGIBLE", "The selected vehicle is not actively bound to this account.");

        var ownerPlan = await passPlans.GetPlanByIdAsync(command.SiteId, command.PlanId, ct)
            ?? throw new ReservationGateException(404, "PASS_PLAN_NOT_FOUND", "The selected pass plan was not found.");
        var frozen = await plans.ValidateAndFreezeAsync(new ValidateAndFreezePassPlanRequest(
            command.SiteId,
            command.PlanId,
            command.PlanRevision,
            command.ProductType,
            command.VehicleType), ct);

        if (frozen.PlanId != command.PlanId || frozen.SiteId != command.SiteId ||
            frozen.PlanRevision != command.PlanRevision || frozen.ProductType != command.ProductType ||
            frozen.VehicleType != command.VehicleType || frozen.EntitlementType != "WHEN_SPACE_AVAILABLE")
            throw InvalidOwner("The plan snapshot does not match the requested pass.");

        var plan = new PassPlanSnapshot(frozen.PlanId, frozen.PlanRevision, frozen.ProductType,
            frozen.EntitlementType, frozen.SiteId, frozen.ZoneId, frozen.VehicleType, frozen.TimeZoneId,
            JsonSerializer.SerializeToElement(frozen.OrdinaryCoverageRules),
            JsonSerializer.SerializeToElement(frozen.EffectivePolicyParams));

        var quote = await financialTerms.QuoteSnapshotAsync(new(
            command.SiteId,
            command.PlanId,
            frozen.PlanRevision,
            command.FinancialTermRevision,
            command.ProductType,
            command.VehicleType), ct);

        if (quote.FinancialTermId != command.FinancialTermId || quote.PlanId != command.PlanId ||
            quote.PlanRevision != frozen.PlanRevision || quote.FinancialTermRevision != command.FinancialTermRevision ||
            quote.ProductType != command.ProductType || quote.VehicleType != command.VehicleType ||
            quote.FullPeriodPrice <= 0 || quote.Currency != "VND")
            throw InvalidOwner("The financial quote does not match the requested pass.");

        var fingerprint = Fingerprint(command, binding.CanonicalPlate);
        var prior = await requests.FindByKeyAsync(accountId, command.IdempotencyKey, ct);
        if (prior is not null)
        {
            if (!string.Equals(prior.Fingerprint, fingerprint, StringComparison.Ordinal))
                throw new ReservationGateException(409, "IDEMPOTENCY_KEY_REUSED", "The idempotency key is already bound to a different pass purchase.");
            return ToResult(prior, plan, quote);
        }

        var now = clock.GetUtcNow();
        var requestId = DeterministicId(accountId, command.IdempotencyKey);
        var payableAmount = command.DemoPurchase ? 2000m : quote.FullPeriodPrice;
        var request = PassSubscriptionRequest.Admit(requestId, userId, accountId, command.IdempotencyKey,
            fingerprint, ownerPlan.TenantId, command.SiteId, command.VehicleId, binding.CanonicalPlate,
            command.VehicleType, command.PlanId, frozen.PlanRevision, quote.FinancialTermId,
            quote.FinancialTermRevision, payableAmount, quote.Currency,
            frozen.EffectivePolicyParams.PaymentHoldMinutes, JsonSerializer.Serialize(plan), JsonSerializer.Serialize(quote), now,
            command.DemoPurchase);
        await using var transaction = await work.BeginTransactionAsync(ct);
        await requests.LockIdempotencyAsync(accountId, command.IdempotencyKey, ct);
        prior = await requests.FindByKeyAsync(accountId, command.IdempotencyKey, ct);
        if (prior is not null)
        {
            if (!string.Equals(prior.Fingerprint, fingerprint, StringComparison.Ordinal))
                throw new ReservationGateException(409, "IDEMPOTENCY_KEY_REUSED", "The idempotency key is already bound to a different pass purchase.");
            await transaction.CommitAsync(ct);
            return ToResult(prior, plan, quote);
        }
        await requests.LockVehicleAsync(ownerPlan.TenantId, command.SiteId, binding.CanonicalPlate, ct);
        if (await requests.HasCurrentOrPendingCoverageAsync(ownerPlan.TenantId, command.SiteId,
                binding.CanonicalPlate, now, ct))
            throw new ReservationGateException(409, "PASS_COVERAGE_ALREADY_EXISTS", "This vehicle already has an active or pending pass for this site.");
        requests.Add(request);
        await access.RequestAsync(new AccountAccessRequestV1(request.Id, request.AttemptId,
            request.AttemptNumber, userId, accountId, "driver", "SUBSCRIBE_MONTHLY_PASS",
            request.AdmittedAt, request.AttemptDeadline, request.OverallDeadline), ct);
        await work.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return ToResult(request, plan, quote);
    }

    private static string Fingerprint(PreparePassPurchaseCommand command, string plate)
    {
        var payload = JsonSerializer.Serialize(new { command.SiteId, command.VehicleId, Plate = plate,
            command.PlanId, command.PlanRevision, command.FinancialTermId, command.FinancialTermRevision,
            command.ProductType, command.VehicleType, command.DemoPurchase });
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));
    }

    private static Guid DeterministicId(Guid accountId, Guid key)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"pass-subscription:{accountId:D}:{key:D}"));
        return new Guid(bytes.AsSpan(0, 16));
    }

    private static PreparePassPurchaseResult ToResult(PassSubscriptionRequest request,
        PassPlanSnapshot plan, PassFinancialTermsSnapshot quote) =>
        new(request.Id, request.State,
            request.State is "PENDING_PAYMENT" or "ACTIVE" ? request.PaymentOrderId : null,
            request.Code,
            request.State is "PENDING_PAYMENT" or "ACTIVE" ? request.PaymentOrderExpiresAt : null,
            plan, quote);

    private static ReservationGateException InvalidOwner(string message) =>
        new(503, "PASS_SNAPSHOT_RESPONSE_INVALID", message);
}
