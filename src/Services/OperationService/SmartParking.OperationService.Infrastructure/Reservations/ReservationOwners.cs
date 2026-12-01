using System.Net.Http.Json;
using System.Text.Json;
using MassTransit;
using SmartParking.OperationService.Application.Reservations;
using SmartParking.OperationService.Application.Passes;
using SmartParking.OperationService.Application.Common.Models.Exceptions;
using SmartParking.OperationService.Domain.Entities;

namespace SmartParking.OperationService.Infrastructure.Reservations;

public sealed class ReservationVehicleClient(HttpClient client) : IReservationVehicleOwner, IPassVehicleOwner
{
    private sealed record Envelope(bool Success, Binding? Data);
    private sealed record Binding(string State, Guid? VehicleId, Guid? AccountId, string? VehicleType, long? Revision, string? CanonicalPlate);
    public async Task<VehicleBindingResult> ResolveAsync(Guid accountId, Guid vehicleId, CancellationToken ct)
    {
        try
        {
            var binding = await ReadBindingAsync(accountId, vehicleId, ct);
            if (binding.State == "INELIGIBLE") return new(false, null, null);
            if (binding.State != "ACTIVE" || binding.AccountId != accountId || binding.VehicleId != vehicleId ||
                binding.Revision is null or <= 0 || string.IsNullOrWhiteSpace(binding.CanonicalPlate) ||
                Domain.GateRules.NormalizePlate(binding.CanonicalPlate) != binding.CanonicalPlate) throw Unavailable();
            return new(binding.VehicleType == "CAR", binding.Revision, binding.CanonicalPlate);
        }
        catch (HttpRequestException) { throw Unavailable(); }
        catch (JsonException) { throw Unavailable(); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw Unavailable(); }
    }

    public async Task<PassVehicleBinding> ResolveForPassAsync(Guid accountId, Guid vehicleId, CancellationToken ct)
    {
        try
        {
            var binding = await ReadBindingAsync(accountId, vehicleId, ct);
            return new PassVehicleBinding(binding.VehicleId, binding.AccountId, binding.State,
                binding.VehicleType, binding.CanonicalPlate, binding.Revision);
        }
        catch (HttpRequestException) { throw Unavailable(); }
        catch (JsonException) { throw Unavailable(); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw Unavailable(); }
    }

    private async Task<Binding> ReadBindingAsync(Guid accountId, Guid vehicleId, CancellationToken ct)
    {
        using var response = await client.PostAsJsonAsync("internal/vehicle-bindings/resolve",
            new { accountId, vehicleId, expectedRevision = (long?)null }, ct);
        if (!response.IsSuccessStatusCode) throw Unavailable();
        var body = await response.Content.ReadFromJsonAsync<Envelope>(cancellationToken: ct);
        if (body is not { Success: true, Data: not null }) throw Unavailable();
        return body.Data;
    }
    private static ReservationGateException Unavailable() => new(503, "OWNER_UNAVAILABLE", "Vehicle binding authority is unavailable.");
}

public sealed class ReservationFactsPublisher(IPublishEndpoint publisher) : IReservationFactsPublisher
{
    public Task FacilityAppliedAsync(FacilityStructureAppliedV1 fact, CancellationToken ct) =>
        publisher.Publish(fact, context => { context.MessageId = fact.EventId; context.CorrelationId = fact.SynchronizationToken; }, ct);
    public async Task HoldChangedAsync(ReservationHoldChangedV1 fact, CancellationToken ct)
    {
        await publisher.Publish(fact, context =>
        { context.MessageId = fact.EventId; context.CorrelationId = fact.WorkflowId; }, ct);
        await AvailabilityChangedAsync(new ReservationAvailabilityChangedV1(Guid.NewGuid(), fact.OccurredAt,
            fact.TenantId, fact.SiteId, fact.SlotId, fact.Start, fact.End, fact.State), ct);
    }
    public Task AvailabilityChangedAsync(ReservationAvailabilityChangedV1 fact, CancellationToken ct) =>
        publisher.Publish(fact, context => { context.MessageId = fact.EventId; }, ct);
    public Task ConfirmedAsync(ReservationConfirmedV1 fact, CancellationToken ct) => publisher.Publish(fact, context =>
    { context.MessageId = fact.EventId; context.CorrelationId = fact.ReservationId; }, ct);
}
