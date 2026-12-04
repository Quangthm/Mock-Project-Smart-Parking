using SmartParking.IoTService.Application.Assistant.Chat;

namespace SmartParking.IoTService.API.Http;

internal sealed record ChatMessageInput(Guid ClientMessageId, long? ExpectedRevision, string? Message, SearchOrigin? Origin = null);
