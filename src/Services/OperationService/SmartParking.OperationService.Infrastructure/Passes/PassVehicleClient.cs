using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using SmartParking.OperationService.Application.Common.Models.Exceptions;
using SmartParking.OperationService.Application.Passes;

namespace SmartParking.OperationService.Infrastructure.Passes;

public sealed class PassVehicleClient(HttpClient client, IHttpContextAccessor context) : IPassVehicleOwner
{
    private sealed record Envelope<T>(bool Success, T? Data);
    private sealed record Binding(string State, Guid? VehicleId, Guid? AccountId, string? VehicleType,
        long? Revision, string? CanonicalPlate);
    private sealed record RegisteredVehicle(Guid Id, string CanonicalPlate, string VehicleType);
    private sealed record VehiclesEnvelope(bool Success, RegisteredVehicle[]? Data);

    public async Task<IReadOnlyList<PassRegisteredVehicle>> ListOwnVehiclesAsync(CancellationToken ct)
    {
        var bearer = context.HttpContext?.Request.Headers.Authorization.ToString();
        if (string.IsNullOrWhiteSpace(bearer))
            throw new ReservationGateException(401, "UNAUTHENTICATED", "Sign in to view your parking passes.");

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "api/vehicles");
            request.Headers.TryAddWithoutValidation("Authorization", bearer);
            using var response = await client.SendAsync(request, ct);
            if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                throw new ReservationGateException(401, "UNAUTHENTICATED", "Session is invalid or revoked.");
            if (response.StatusCode == System.Net.HttpStatusCode.Forbidden)
                throw new ReservationGateException(403, "FORBIDDEN", "Access to registered vehicles is denied.");
            if (!response.IsSuccessStatusCode) throw Unavailable();

            var result = await response.Content.ReadFromJsonAsync<VehiclesEnvelope>(
                new JsonSerializerOptions(JsonSerializerDefaults.Web), ct);
            if (result is not { Success: true, Data: not null }) throw Unavailable();
            return result.Data
                .Where(x => !string.IsNullOrWhiteSpace(x.CanonicalPlate))
                .Select(x => new PassRegisteredVehicle(x.Id, x.CanonicalPlate, x.VehicleType))
                .ToArray();
        }
        catch (ReservationGateException) { throw; }
        catch (HttpRequestException) { throw Unavailable(); }
        catch (JsonException) { throw Unavailable(); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw Unavailable(); }
    }

    public async Task<PassVehicleBinding> ResolveForPassAsync(Guid accountId, Guid vehicleId, CancellationToken ct)
    {
        try
        {
            using var response = await client.PostAsJsonAsync("internal/vehicle-bindings/resolve",
                new { accountId, vehicleId, expectedRevision = (long?)null }, ct);
            if (!response.IsSuccessStatusCode) throw Unavailable();
            var result = await response.Content.ReadFromJsonAsync<Envelope<Binding>>(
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
