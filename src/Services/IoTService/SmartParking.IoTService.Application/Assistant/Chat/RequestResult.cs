using MediatR;
using SmartParking.IoTService.Application.Assistant.Authorization;
using SmartParking.IoTService.Application.Assistant.Guest;

namespace SmartParking.IoTService.Application.Assistant.Chat;

public sealed record RequestResult(Guid RequestId, Guid ClientMessageId, Guid ConversationId, string State,
    long Revision, Guid UserMessageId, ChatMessage? Answer, RequestError? RequestError,
    DateTimeOffset CreatedAt, DateTimeOffset? FinishedAt);
