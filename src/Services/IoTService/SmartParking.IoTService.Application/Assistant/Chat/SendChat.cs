using MediatR;
using SmartParking.IoTService.Application.Assistant.Authorization;
using SmartParking.IoTService.Application.Assistant.Guest;

namespace SmartParking.IoTService.Application.Assistant.Chat;

public sealed record SendChat(Guid ConversationId, Guid ClientMessageId, long? ExpectedRevision, string? Message, SearchOrigin? Origin = null) : IRequest<RequestResult>
{
    public override string ToString() => "[CHAT MESSAGE REDACTED]";
}
