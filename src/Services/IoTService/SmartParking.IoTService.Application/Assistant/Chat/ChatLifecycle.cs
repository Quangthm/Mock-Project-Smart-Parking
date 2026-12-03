using MediatR;
using SmartParking.IoTService.Application.Assistant.Authorization;
using SmartParking.IoTService.Application.Assistant.Guest;

namespace SmartParking.IoTService.Application.Assistant.Chat;

public static class ChatLifecycle
{
    public const long MaxRevision = 9007199254740991;
    public static void Admission(Conversation conversation, bool running, long expected)
    {
        if (running) throw new ChatFailure(409, "CONVERSATION_BUSY");
        if (conversation.Revision != expected || expected > MaxRevision - 2) throw new ChatFailure(409, "REVISION_CONFLICT");
    }
    public static bool CanFinish(string state) => state == "running";
    public static RequestError Error(string code) => new(code, "The answer could not be completed. Retrieve this request before trying a new message.", code != "INVALID_MODEL_OUTPUT");
}
