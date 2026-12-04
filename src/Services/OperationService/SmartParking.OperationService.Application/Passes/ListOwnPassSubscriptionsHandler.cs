using System.Text.Json;
using MediatR;
using SmartParking.OperationService.Domain;
using SmartParking.OperationService.Domain.Entities;
using SmartParking.OperationService.Application.Reservations;
using SmartParking.OperationService.Domain.PassPlans;

namespace SmartParking.OperationService.Application.Passes;

public sealed class ListOwnPassSubscriptionsHandler(
    ICurrentActor actor,
    IPassSubscriptionRequestRepository requests,
    IPassVehicleOwner vehicles,
    TimeProvider clock) : IRequestHandler<ListOwnPassSubscriptionsQuery, IReadOnlyList<PassSubscriptionSummary>>
{
    public async Task<IReadOnlyList<PassSubscriptionSummary>> Handle(
        ListOwnPassSubscriptionsQuery query,
        CancellationToken ct)
    {
        var (_, accountId) = AdmissionActor.RequireDriver(actor);
        var now = clock.GetUtcNow();
        var registeredVehicles = await vehicles.ListOwnVehiclesAsync(ct);
        var vehiclesByPlate = registeredVehicles
            .Where(x => !string.IsNullOrWhiteSpace(x.CanonicalPlate))
            .GroupBy(x => GateRules.NormalizePlate(x.CanonicalPlate), StringComparer.Ordinal)
            .ToDictionary(x => x.Key, x => x.First(), StringComparer.Ordinal);
        var ownedRequests = await requests.ListOwnAsync(accountId, now, ct);
        var activeVehicles = await requests.ListActiveSubscribedVehiclesAsync(
            vehiclesByPlate.Keys.ToArray(), now, ct);
        var requestsById = ownedRequests.ToDictionary(x => x.Id);

        var activePasses = activeVehicles.Select(vehicle =>
        {
            requestsById.TryGetValue(vehicle.SubscriptionId, out var request);
            var canonicalPlate = GateRules.NormalizePlate(vehicle.LicensePlate);
            if (!vehiclesByPlate.TryGetValue(canonicalPlate, out var registeredVehicle))
                throw new InvalidOperationException("A subscribed vehicle did not match its registered plate.");
            return ToSubscribedVehicleSummary(vehicle, registeredVehicle, request);
        });
        var pendingPasses = ownedRequests
            .Where(x => x.State is "PENDING_AUTHORIZATION" or "PENDING_ORDER" or "PENDING_PAYMENT")
            .Select(ToRequestSummary);

        return activePasses.Concat(pendingPasses)
            .OrderByDescending(x => x.ActiveAt ?? x.PaymentExpiresAt ?? DateTimeOffset.MinValue)
            .ToArray();
    }

    private static PassSubscriptionSummary ToSubscribedVehicleSummary(
        SubscribedVehicleRow vehicle,
        PassRegisteredVehicle registeredVehicle,
        PassSubscriptionRequest? request)
    {
        var plan = request is null ? null : ReadPlan(request);
        return new(
            vehicle.SubscriptionId,
            "ACTIVE",
            vehicle.SiteId,
            registeredVehicle.VehicleId,
            vehicle.LicensePlate,
            vehicle.VehicleType,
            request?.PlanId,
            plan?.ProductType,
            request?.Amount,
            request?.Currency,
            vehicle.ActiveAt,
            vehicle.ExpireAt,
            null,
            request?.PaymentOrderId);
    }

    private static PassSubscriptionSummary ToRequestSummary(PassSubscriptionRequest request)
    {
        var plan = ReadPlan(request);
        return new(
            request.Id,
            request.State,
            request.SiteId,
            request.VehicleId,
            request.LicensePlate,
            request.VehicleType,
            request.PlanId,
            plan.ProductType,
            request.Amount,
            request.Currency,
            request.ActiveAt,
            request.ExpireAt,
            request.PaymentOrderExpiresAt,
            request.PaymentOrderId);
    }

    private static PassPlanSnapshot ReadPlan(PassSubscriptionRequest request)
    {
        var plan = JsonSerializer.Deserialize<PassPlanSnapshot>(request.PlanSnapshotJson)
            ?? throw new JsonException("The pass plan snapshot is missing.");
        if (plan.ProductType is not ("MONTHLY" or "YEARLY"))
            throw new JsonException("The pass plan snapshot has an invalid product type.");
        return plan;
    }
}
