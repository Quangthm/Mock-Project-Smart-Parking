using MediatR;
using SmartParking.IoTService.Application.Assistant.Authorization;
using SmartParking.IoTService.Application.Assistant.Guest;

namespace SmartParking.IoTService.Application.Assistant.Chat;

public interface IChatStore
{
    Task<bool> Ready(CancellationToken ct);
    Task<CreatedConversation?> FindCreation(ChatScope scope, Guid key, string locale, CancellationToken ct);
    Task<CreatedConversation> Create(CurrentActor actor, Guid key, string locale, CancellationToken ct);
    Task<Conversation> Get(ChatScope scope, Guid conversation, CancellationToken ct);
    Task<IReadOnlyList<Conversation>> List(ChatScope scope, ChatCursor cursor, CancellationToken ct);
    Task<(Conversation Conversation, IReadOnlyList<ChatMessage> Messages, Guid? Active)> Messages(ChatScope scope, Guid conversation, ChatCursor cursor, CancellationToken ct);
    Task<RequestResult?> Lookup(ChatScope scope, Guid conversation, Guid key, string? fingerprint, CancellationToken ct);
    Task<Admission> Admit(ChatScope scope, SendChat input, string fingerprint, ChatSnapshot snapshot, int deadlineMs, CancellationToken ct);
    Task<IReadOnlyList<ContextTurn>> Context(ChatScope scope, Guid conversation, CancellationToken ct);
    Task<bool> DispatchAllowed(ChatScope scope, Guid conversation, Guid key, CancellationToken ct);
    Task<RequestResult> Finish(ChatScope scope, Guid conversation, Guid key, GuestReply? answer, string? error, bool cancel, CancellationToken ct);
    Task Reset(ChatScope scope, Guid conversation, CancellationToken ct);
    Task<Conversation> Restore(ChatScope scope, Guid conversation, CancellationToken ct);
    Task Recover(CancellationToken ct);
    Task Purge(CancellationToken ct);
}

// Transport lifecycle, not a business workflow or reservation state machine.
