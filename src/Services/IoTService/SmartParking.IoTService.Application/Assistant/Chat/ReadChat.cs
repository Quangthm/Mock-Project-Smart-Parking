using MediatR;
using SmartParking.IoTService.Application.Assistant.Authorization;
using SmartParking.IoTService.Application.Assistant.Guest;

namespace SmartParking.IoTService.Application.Assistant.Chat;

public sealed record ReadChat(Guid ConversationId, Guid? ClientMessageId = null, bool Cancel = false) : IRequest<object>;
