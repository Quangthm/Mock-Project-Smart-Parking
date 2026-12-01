using MediatR;
using SmartParking.IoTService.Application.Assistant.Authorization;
using SmartParking.IoTService.Application.Assistant.Guest;

namespace SmartParking.IoTService.Application.Assistant.Chat;

public sealed record History(Conversation Conversation, IReadOnlyList<ChatMessage> Items, string? NextCursor, Guid? ActiveRequestClientMessageId);
