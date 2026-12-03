using MediatR;

namespace SmartParking.IoTService.Application.Assistant.Guest;

public sealed record GuestReply(Guid RequestId, string Mode, string Outcome, string Content,
    GuestSource[] Sources, object[] Cards, GuestAction[] Actions)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? ReplyLocale { get; init; }
}
