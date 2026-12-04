namespace SmartParking.IoTService.Application.Assistant.Knowledge;

public sealed record GroundedReply(string Reply, IReadOnlyList<GroundedSource> Sources, string? Provider, string? Model, string Mode = "provider", string? Kind = null);
