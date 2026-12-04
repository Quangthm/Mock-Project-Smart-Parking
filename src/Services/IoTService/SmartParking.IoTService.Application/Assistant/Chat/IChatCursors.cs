using MediatR;
using SmartParking.IoTService.Application.Assistant.Authorization;
using SmartParking.IoTService.Application.Assistant.Guest;

namespace SmartParking.IoTService.Application.Assistant.Chat;

public interface IChatCursors
{
    string Encode(ChatCursor cursor);
    ChatCursor Decode(string cursor);
}
