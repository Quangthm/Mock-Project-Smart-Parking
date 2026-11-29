namespace SmartParking.IoTService.Application.Assistant.Knowledge;

// The rejected model reply and a short, content-free reason. Never carries user text beyond the question.
public sealed record KnowledgeChatRevision(string PreviousReply, string Problem);
