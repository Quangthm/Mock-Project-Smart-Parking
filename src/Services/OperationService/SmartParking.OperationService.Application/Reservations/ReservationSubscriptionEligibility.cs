using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SmartParking.OperationService.Application.Common.Models.Exceptions;
using SmartParking.OperationService.Application.Passes;
using SmartParking.OperationService.Domain.Entities;
using SmartParking.OperationService.Domain.PassPlans;
using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.OperationService.Application.Reservations;

public sealed class ReservationSubscriptionEligibility(IPassSubscriptionRequestRepository subscriptions)
    : IReservationSubscriptionEligibility
{
    internal const string ReviewRequired = "PASS_COVERAGE_REVIEW_REQUIRED";

    public Task LockAsync(string canonicalPlate, Guid tenantId, Guid siteId, CancellationToken ct) =>
        subscriptions.LockVehicleAsync(tenantId, siteId, canonicalPlate, ct);

    public async Task<PlateCoverage> EvaluateAsync(string canonicalPlate, Guid tenantId, Guid siteId,
        ReservationInterval interval, DateTimeOffset now, CancellationToken ct)
    {
        IReadOnlyList<(PassSubscriptionRequest? Request, SubscribedVehicleRow? Entitlement)> candidates;
        try
        {
            candidates = await subscriptions.ReadReservationCoverageAsync(tenantId, siteId, canonicalPlate, now,
                interval.Start, interval.End, ct);
        }
        catch (Exception error) when (!ct.IsCancellationRequested && error is DbException or TimeoutException)
        {
            throw new ReservationGateException(503, "OWNER_UNAVAILABLE", "Parking pass evidence is temporarily unavailable.");
        }
        if (candidates.Count == 0) return new(false, "none-v1");
        if (candidates.Count != 1) throw BookingContracts.InvalidOwner();

        var (request, entitlement) = candidates[0];
        if (request is null || entitlement is null || request.State != "ACTIVE" ||
            request.TenantId != tenantId || entitlement.TenantId != tenantId ||
            request.SiteId != siteId || entitlement.SiteId != siteId ||
            request.LicensePlate != canonicalPlate || entitlement.LicensePlate != canonicalPlate ||
            request.VehicleType != "CAR" || entitlement.VehicleType != "CAR" ||
            request.Id != entitlement.SubscriptionId || request.PaymentOrderId is null ||
            request.PaymentOrderId == Guid.Empty || request.PaymentEventId is null || request.PaymentEventId == Guid.Empty ||
            entitlement.TransactionId == Guid.Empty || request.PaymentTransactionId != entitlement.TransactionId ||
            request.ActiveAt != entitlement.ActiveAt || request.ExpireAt != entitlement.ExpireAt ||
            entitlement.ActiveAt > now || entitlement.ExpireAt <= now ||
            entitlement.ActiveAt >= interval.End || entitlement.ExpireAt <= interval.Start)
            throw BookingContracts.InvalidOwner();

        PassPlanSnapshot? plan;
        try { plan = JsonSerializer.Deserialize<PassPlanSnapshot>(request.PlanSnapshotJson); }
        catch (JsonException) { throw BookingContracts.InvalidOwner(); }
        if (plan is null || plan.PlanId == Guid.Empty || plan.PlanId != request.PlanId ||
            plan.PlanRevision <= 0 || plan.PlanRevision != request.PlanRevision || plan.SiteId != siteId ||
            plan.VehicleType != "CAR" || string.IsNullOrWhiteSpace(plan.TimeZoneId) ||
            plan.ZoneId == Guid.Empty || plan.ProductType is not ("MONTHLY" or "YEARLY") ||
            plan.EntitlementType != "WHEN_SPACE_AVAILABLE")
            throw BookingContracts.InvalidOwner();

        var rules = plan.OrdinaryCoverageRules;
        if (rules.ValueKind != JsonValueKind.Object ||
            !rules.TryGetProperty("dayCovered", out var day) || day.ValueKind is not (JsonValueKind.True or JsonValueKind.False) ||
            !rules.TryGetProperty("nightCovered", out var night) || night.ValueKind is not (JsonValueKind.True or JsonValueKind.False) ||
            !rules.TryGetProperty("excludedZoneIds", out var zones) || zones.ValueKind != JsonValueKind.Array ||
            zones.EnumerateArray().Any(zone => zone.ValueKind != JsonValueKind.String || !zone.TryGetGuid(out var id) || id == Guid.Empty) ||
            (!day.GetBoolean() && !night.GetBoolean()))
            throw BookingContracts.InvalidOwner();

        if (plan.ProductType != "MONTHLY" || plan.ZoneId is not null || zones.GetArrayLength() != 0 ||
            !day.GetBoolean() || !night.GetBoolean() || interval.Start < entitlement.ActiveAt ||
            interval.End > entitlement.ExpireAt)
            throw new ReservationGateException(409, ReviewRequired,
                "This parking pass cannot be applied to the whole reservation. Choose another space or time.");

        // The public quote exposes the revision token. Bind it to immutable settlement and
        // purchased terms without exposing the pass purchase or Payment transaction identifiers.
        var identity = FormattableString.Invariant(
            $"{request.Id:N}/{plan.PlanId:N}/{plan.PlanRevision}/{entitlement.TransactionId:N}/{entitlement.ActiveAt.UtcTicks}/{entitlement.ExpireAt.UtcTicks}");
        return new(true, "pass-v1:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity))));
    }
}
