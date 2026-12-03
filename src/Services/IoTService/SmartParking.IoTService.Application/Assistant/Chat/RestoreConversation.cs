using MediatR;

namespace SmartParking.IoTService.Application.Assistant.Chat;

public sealed record RestoreConversation(Guid ConversationId) : IRequest<Conversation>;
