using MediatR;
using SmartParking.IoTService.Application.Assistant.Authorization;
using SmartParking.IoTService.Application.Assistant.Guest;

namespace SmartParking.IoTService.Application.Assistant.Chat;

public sealed record ChatMessage(Guid Id, long Sequence, string Role, string Content, DateTimeOffset CreatedAt,
    Guid ClientMessageId, string? Outcome, GuestSource[] Sources, object[] Actions, string Mode, object[] Cards);
