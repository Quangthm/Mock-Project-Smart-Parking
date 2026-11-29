using System.Text.RegularExpressions;
using SmartParking.IoTService.Application.Assistant.Chat;
using SmartParking.IoTService.Application.Assistant.Navigation;

namespace SmartParking.IoTService.Application.Assistant.Guest;

// SPARK-273 TH: the reply of the llm pipeline when the model failed or was blocked and the legacy
// retrieval found nothing. It replaces the generic legacy "unknown" text on that path only; the pure
// legacy pipeline keeps its text. It never claims that anything was done.
internal static class KnowledgeChatFallback
{
    private static readonly Regex Cancel = new(@"\b(?:huy|cancel)\b", RegexOptions.CultureInvariant);
    private static readonly Regex Gate = new(
        @"\b(?:mo|nhac|nang|open|lift|raise)\b.{0,40}\b(?:thanh chan|barie|barrier|cong|gate)\b", RegexOptions.CultureInvariant);
    private static readonly Regex Price = new(
        @"\b(?:doi|sua|chinh|tang|giam|cap nhat|change|update|set|raise|lower|edit)\b.{0,40}\b(?:gia|price|prices|rate|rates|pricing)\b",
        RegexOptions.CultureInvariant);
    private static readonly Regex Ai = new(
        @"\b(?:tat(?! ca)|bat|dung|ngung|turn off|turn on|disable|enable|stop)\b.{0,30}\b(?:ai|chatbot|chat|provider|providers)\b",
        RegexOptions.CultureInvariant);
    // Every verb of the categories above plus other write verbs. "tất cả" (all) is not "tắt" (turn off).
    private static readonly Regex Write = new(
        @"\b(?:huy|cancel|mo|nhac|nang|doi|sua|chinh|tang|giam|cap nhat|xoa|tao|dat|duyet|hoan tien|tat(?! ca)|bat|dung|ngung|khoa|" +
        @"change|update|set|raise|lower|edit|delete|remove|create|book|open|approve|refund|disable|enable|lift|stop|turn off|turn on)\b",
        RegexOptions.CultureInvariant);
    // Explicit consent makes even a question-like message a command.
    private static readonly Regex Consent = new(@"\b(?:dong y|xac nhan|chap nhan|i agree|i confirm|i accept|go ahead)\b", RegexOptions.CultureInvariant);
    // Polite request markers count only when the message asks no question. "ho" is "hộ" only before a pronoun
    // or at the end: "họ" (they), "hồ sơ" (profile) and "hỗ trợ" (support) are not request markers.
    private static readonly Regex Request = new(
        @"\b(?:giup|gium|dum|ho (?:toi|minh|em|anh|chi|tui|nhe|voi|di)|cho (?:toi|minh)|nho ban|lam on|muon|want to|" +
        @"for me|please|can you|could you)\b|\b(?:ho|nhe|di|voi)$",
        RegexOptions.CultureInvariant);
    private static readonly Regex Imperative = new(
        @"^(?:(?:hay|vui long|xin|lam on|nho ban|ban|ok|please)\s+)*(?:huy|cancel|mo|nhac|nang|doi|sua|chinh|tang|giam|xoa|tao|dat|duyet|" +
        @"hoan|tat|bat|dung|ngung|khoa|change|update|delete|remove|create|book|open|approve|refund|disable|enable|lift|raise|stop|turn)\b",
        RegexOptions.CultureInvariant);
    private static readonly Regex Question = new(
        @"\b(?:bao nhieu|the nao|nhu the nao|o dau|cach|lam sao|duoc khong|co duoc|khong|chua|nao|may gio|hieu|biet|giai thich|" +
        @"chinh sach|how|what|where|when|which|why|can i|do i|explain|tell me|policy)\b",
        RegexOptions.CultureInvariant);

    internal static string Reply(string message, string role, bool en)
    {
        var text = ReadTools.Normalize(message);
        if (Action(message, text) is not { } action)
            return en
                ? "The assistant could not answer this question yet. Try asking in another way, for example about a policy or the screen you need."
                : "Trợ lý chưa trả lời được câu này. Bạn có thể hỏi lại theo cách khác, ví dụ hỏi về một quy định hoặc màn hình cần dùng.";

        var refusal = en ? "Chat does not perform this action." : "Chat không thực hiện thao tác này.";
        return AssistantPromptResources.FallbackRoute(role, action, en) is { } route
            ? refusal + " " + route
            : refusal + (en
                ? " The assistant could not answer this request yet; you can ask how to do it yourself or which screen to use."
                : " Trợ lý chưa trả lời được yêu cầu này; bạn có thể hỏi cách tự làm hoặc màn hình cần dùng.");
    }

    // SPARK-273 TJ: the llm reply when the provider failed, timed out or had no candidate. A request to perform
    // something keeps the refusal and the role route of Reply; every reply says the assistant is busy for now.
    internal static string Unavailable(string message, string role, bool en)
    {
        // After a refusal the note asks to retry other questions, not the action chat never performs.
        var busy = en
            ? "The assistant is temporarily busy; for other questions, please try again in a few minutes."
            : "Trợ lý đang tạm thời bận; với câu hỏi khác, vui lòng thử lại sau ít phút.";
        if (Action(message, ReadTools.Normalize(message)) is not { } action)
            return en
                ? "The assistant is temporarily busy and could not answer this question; please try again in a few minutes."
                : "Trợ lý đang tạm thời bận nên chưa trả lời được câu này, vui lòng thử lại sau ít phút.";
        var refusal = en ? "Chat does not perform this action." : "Chat không thực hiện thao tác này.";
        return AssistantPromptResources.FallbackRoute(role, action, en) is { } route
            ? refusal + " " + route + " " + busy
            : refusal + " " + busy;
    }

    // null when the message is not a request to perform something. The category picks a Navigation route.
    internal static string? Action(string message, string normalized)
    {
        if (!Write.IsMatch(normalized)) return null;
        var asked = Consent.IsMatch(normalized) || !Question.IsMatch(normalized) &&
            (Request.IsMatch(normalized) || Imperative.IsMatch(normalized) && !message.Contains('?'));
        if (!asked) return null;
        if (Gate.IsMatch(normalized)) return "gate";
        if (Price.IsMatch(normalized)) return "price";
        if (Ai.IsMatch(normalized)) return "ai";
        return Cancel.IsMatch(normalized) ? "cancel" : "other";
    }
}
