using System.Text.Json.Serialization;

namespace SmartParking.OperationService.Infrastructure.Clients;

internal sealed record FacilityLayoutEnvelopeDto(
    [property: JsonPropertyName("success")] bool Success,
    [property: JsonPropertyName("data")] FacilityLayoutDataDto? Data);
