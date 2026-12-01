using SmartParking.IoTService.Application.Assistant.Guest;

namespace SmartParking.IoTService.Application.Assistant.Knowledge;

internal static class DemoKnowledgeContainment
{
    // C-D14: exclude known outdated booking modes/payment wording until owner-reviewed publication.
    // This is runtime selection only; the published corpus and its hashes stay untouched.
    internal const string Vietnamese = "Thông tin hướng dẫn đặt chỗ này đang được cập nhật. Bạn có thể tìm bãi và kiểm tra thông tin đặt chỗ trực tiếp trên màn hình Search Parking.";
    internal const string English = "This booking guidance is being updated. You can find parking and review booking information directly on the Search Parking screen.";

    internal static GuestReply? Reply(Guid request, string question, bool english, PublicKnowledge knowledge,
        DemoKnowledgeContainmentOptions? options = null)
    {
        if (options?.Enabled == false || !knowledge.Articles.Any(Outdated)) return null;
        var text = Chat.ReadTools.Normalize(question);
        var intent = GuestFaqPresentation.Resolve(question, knowledge.Articles)?.Intent ?? GuestIntents.Resolve(question, knowledge.Articles, guestPolicyHelp: true);
        if (intent is "unrelated" or "off-topic" or "out-of-scope" || GuestIntents.LocalReply(intent, request, english) is not null) return null;
        if (GuestIntents.ArticleId(intent) != "booking-guide" && intent is not ("unknown" or "dynamic")) return null;
        if (GuestIntents.ArticleId(intent) != "booking-guide" &&
            !System.Text.RegularExpressions.Regex.IsMatch(text, @"\b(?:booking modes?|preferred.slot|capacity booking|zone booking|deposit|payment hold|hold time|che do dat|giu cho|tien coc|dat coc|gia duong)\b")) return null;
        return new(request, "system", "clarification", english ? English : Vietnamese, [], [], []);
    }

    internal static PublicKnowledge Apply(PublicKnowledge knowledge, DemoKnowledgeContainmentOptions? options = null) => options?.Enabled == false ? knowledge : knowledge with
    {
        Articles = knowledge.Articles.Where(article => !Outdated(article)).ToArray()
    };

    private static bool Outdated(PublicArticle article) => article.Id == "booking-guide" &&
        (article.Vi.Contains("theo sức chứa", StringComparison.OrdinalIgnoreCase) ||
         article.En.Contains("capacity booking", StringComparison.OrdinalIgnoreCase) ||
         article.En.Contains("positive price", StringComparison.OrdinalIgnoreCase));
}
