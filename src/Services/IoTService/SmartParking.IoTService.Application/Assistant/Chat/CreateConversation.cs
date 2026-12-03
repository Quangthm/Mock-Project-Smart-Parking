using MediatR;
using SmartParking.IoTService.Application.Assistant.Authorization;
using SmartParking.IoTService.Application.Assistant.Guest;

namespace SmartParking.IoTService.Application.Assistant.Chat;

public sealed record CreateConversation(Guid ClientConversationId, string? Locale) : IRequest<CreatedConversation>;
