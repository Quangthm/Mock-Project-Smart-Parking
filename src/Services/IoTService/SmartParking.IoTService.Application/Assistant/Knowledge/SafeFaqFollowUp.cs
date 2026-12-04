using SmartParking.IoTService.Application.Assistant.Chat;

namespace SmartParking.IoTService.Application.Assistant.Knowledge;

internal static class SafeFaqFollowUp
{
    internal static bool Matches(string question) => ReadTools.Normalize(question) is
        "noi ro hon" or "giai thich them" or "tell me more" or "explain more" or "con gi nua";

    internal static string Question(string question, IReadOnlyList<ContextTurn> turns, bool english)
    {
        // Store.Context is newest first. Never skip an unsafe turn to recover an older topic.
        if (!Matches(question) || turns.FirstOrDefault() is not { } previous ||
            previous.Answer.Role != "assistant" || previous.Answer.Mode is not ("ai" or "knowledge") ||
            previous.Answer.Outcome != "answered" || previous.Answer.Sources.Length == 0 ||
            previous.Answer.Cards.Length != 0 || previous.Answer.Actions.Length != 0 ||
            previous.Question.Length > 3800 || !ProviderPrivacy.CanSendQuestion(previous.Question)) return question;
        return (english ? "Explain in more detail: " : "Giải thích chi tiết hơn: ") + previous.Question;
    }
}
