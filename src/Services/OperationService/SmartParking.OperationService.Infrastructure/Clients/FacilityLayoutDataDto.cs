using System.Text.Json.Serialization;

namespace SmartParking.OperationService.Infrastructure.Clients;

internal sealed record FacilityLayoutDataDto(
    [property: JsonPropertyName("slots")] IReadOnlyList<FacilityLayoutSlotDto>? Slots);
