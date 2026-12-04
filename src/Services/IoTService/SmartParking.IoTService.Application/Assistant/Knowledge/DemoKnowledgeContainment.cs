using System.Text.RegularExpressions;
using SmartParking.IoTService.Application.Assistant.Chat;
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
        var presentation = GuestFaqPresentation.Resolve(question, knowledge.Articles);
        var inquiry = presentation?.Question ?? question;
        var text = ReadTools.Normalize(inquiry);
        var wording = PublicWorkflowQuestions.NormalizeWording(inquiry);
        var intent = presentation?.Intent ?? GuestIntents.Resolve(question, knowledge.Articles, guestPolicyHelp: true);
        // Only booking guidance is affected by the stale publication. Never swallow other FAQ topics,
        // assistant capability questions, requested writes or allocation alternatives.
        if (Regex.IsMatch(text, @"\b(?:giup toi|ho toi|for me|chatbot|chat nay|phan sang|phan cho|cho khac|alternative|reallocat\w*)\b")) return null;
        // Match the current question before intent classification: multi-question and unknown intents
        // must not send known outdated booking guidance to either FAQ pipeline.
        if (ReadTools.CanRead(text) || PublicWorkflowQuestions.OutsideParking(PublicWorkflowQuestions.Focus(wording)) ||
            PublicWorkflowQuestions.MatchPublicGuidance(wording) is "reservation-navigation" or "reservation-load-guidance" or "parking-notice-missing" ||
            Regex.IsMatch(text,
            @"\b(?:huy|hoan(?! (?:thanh|tat|thien|hao)\b)|cancel\w*|refund\w*|goi (?:thang|nam)|" +
                @"ve (?:gui xe )?(?:theo )?(?:thang|nam)|gui xe theo thang|(?:monthly|yearly|annual) (?:parking )?(?:pass|plan|package)|thong bao|notifications?)\b")) return null;
        // Multiple booking-guidance clauses (G4) are contained together. Mixed business topics
        // keep the existing clarification/fallback instead of being mistaken for booking guidance.
        if (PublicWorkflowQuestions.HasMultipleQuestions(inquiry, wording) && Regex.Split(text, @"[?!.;]|\b(?:va|and)\b")
            .Where(clause => !string.IsNullOrWhiteSpace(clause)).Any(clause => !Guidance(clause))) return null;
        if (ExplicitGuidance(text) || GuestIntents.ArticleId(intent) == "booking-guide" && Guidance(text))
            return new(request, "system", "clarification", english ? English : Vietnamese, [], [], []);
        // Retrieval may label limits or allocation as booking-guide. Contain explicit guidance only.
        return null;
    }

    private static bool ExplicitGuidance(string text) =>
        !Regex.IsMatch(text, @"\b(?:giup toi|ho toi|for me)\b") && (
        Regex.IsMatch(text, @"\b(?:huong dan|cach|cac buoc|tung buoc|quy trinh)\b") &&
        Regex.IsMatch(text, @"\b(?:dat cho|dat xe|booking|reservation)\b") ||
        Regex.IsMatch(text, @"\b(?:che do dat|dat theo (?:khu vuc|suc chua|o)|giu cho|thoi han giu|tien coc|dat coc|tra truoc khi dat|" +
            @"how to (?:book|reserve)|how (?:do|can|should) i (?:book|reserve)|booking steps|booking modes?|zone booking|capacity booking|deposit|payment hold|hold time)\b"));

    private static bool Guidance(string text) => ExplicitGuidance(text) ||
        Regex.IsMatch(text, @"\b(?:steps to (?:book|reserve)|booking process|how early can i (?:book|reserve)|how many days ahead can i (?:book|reserve)|where (?:do|can|should) i (?:start to )?(?:book|reserve)|^reserve a spot$|dat truoc|dat cho|book cho|giu mot cho.{0,50}lam sao|cho gui xe.{0,35}book|doi sang.{0,30}sau khi chon bai|(?:book|reserve)\b.{0,90}(?:bam o dau|bat dau o man hinh))\b");

    internal static PublicKnowledge Apply(PublicKnowledge knowledge, DemoKnowledgeContainmentOptions? options = null) => options?.Enabled == false ? knowledge : knowledge with
    {
        Articles = knowledge.Articles.Where(article => !Outdated(article)).ToArray()
    };

    private static bool Outdated(PublicArticle article) => article.Id == "booking-guide" &&
        (article.Vi.Contains("theo sức chứa", StringComparison.OrdinalIgnoreCase) ||
         article.En.Contains("capacity booking", StringComparison.OrdinalIgnoreCase) ||
         article.En.Contains("positive price", StringComparison.OrdinalIgnoreCase));
}
