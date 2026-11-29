namespace SmartParking.IoTService.Application.Assistant.Knowledge;

public static class KnowledgeChatKinds
{
    public const string Answer = "answer", Clarify = "clarify", Handoff = "handoff", Limit = "limit";
    public static bool IsValid(string? kind) => kind is Answer or Clarify or Handoff or Limit;
}
