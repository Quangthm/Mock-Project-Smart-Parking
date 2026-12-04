using MediatR;

namespace SmartParking.IoTService.Application.Assistant.Guest;

public sealed record GuestMessage(Guid RequestId, string? Message, string? Locale,
    SmartParking.IoTService.Application.Assistant.Chat.SearchOrigin? Origin = null) : IRequest<GuestReply>
{
    // SPARK-273 TI: "operator" only when the endpoint verified an Operator bearer token; never read from the body.
    [System.Text.Json.Serialization.JsonIgnore]
    public string Role { get; init; } = "guest";

    public override string ToString() => "[GUEST MESSAGE REDACTED]";
}
