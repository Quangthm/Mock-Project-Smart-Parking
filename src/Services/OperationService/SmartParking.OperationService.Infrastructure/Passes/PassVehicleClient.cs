using System.Net.Http.Json;
using System.Text.Json;
using SmartParking.OperationService.Application.Common.Models.Exceptions;
using SmartParking.OperationService.Application.Passes;

namespace SmartParking.OperationService.Infrastructure.Passes;

public sealed class PassVehicleClient(HttpClient client) : IPassVehicleOwner
{
    private sealed record Envelope(bool Success, Binding? Data);
    private sealed record Binding(string State, Guid? VehicleId, Guid? AccountId, string? VehicleType,
        long? Revision, string? CanonicalPlate);

    public async Task<PassVehicleBinding> ResolveForPassAsync(Guid accountId, Guid vehicleId, CancellationToken ct)
    {
        try
        {
            using var response = await client.PostAsJsonAsync("internal/vehicle-bindings/resolve",
                new { accountId, vehicleId, expectedRevision = (long?)null }, ct);
            if (!response.IsSuccessStatusCode) throw Unavailable();
            var result = await response.Content.ReadFromJsonAsync<Envelope>(
                new JsonSerializerOptions(JsonSerializerDefaults.Web), ct);
            if (result is not { Success: true, Data: not null }) throw Unavailable();
            var binding = result.Data;
            return new PassVehicleBinding(binding.VehicleId, binding.AccountId, binding.State,
                binding.VehicleType, binding.CanonicalPlate, binding.Revision);
        }
        catch (ReservationGateException) { throw; }
        catch (HttpRequestException) { throw Unavailable(); }
        catch (JsonException) { throw Unavailable(); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw Unavailable(); }
    }

    private static ReservationGateException Unavailable() =>
        new(503, "OWNER_UNAVAILABLE", "Vehicle binding authority is unavailable.");
}
