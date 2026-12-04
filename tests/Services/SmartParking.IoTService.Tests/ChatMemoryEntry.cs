using SmartParking.IoTService.Application.Assistant.Chat;

namespace SmartParking.IoTService.Tests;

internal sealed class ChatMemoryEntry(ChatScope owner, Guid key, Conversation conversation)
{
    public ChatScope Owner = owner;
    public Guid Key = key;
    public Conversation Conversation = conversation;
    public bool Deleted;
    public List<ChatMessage> Messages = [];
    public Dictionary<Guid, (string Fingerprint, RequestResult Result, DateTimeOffset Deadline)> Requests = [];
}
