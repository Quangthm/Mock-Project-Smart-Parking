using System.Text.Json.Serialization;

namespace SmartParking.OperationService.Infrastructure.Clients;

internal sealed record FacilityLayoutSlotDto(
    [property: JsonPropertyName("slotId")] Guid SlotId,
    [property: JsonPropertyName("slotCode")] string? SlotCode,
    [property: JsonPropertyName("supportedVehicleType")] string? SupportedVehicleType,
    [property: JsonPropertyName("physicalState")] string? PhysicalState,
    [property: JsonPropertyName("reservationState")] string? ReservationState);
