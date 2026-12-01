using System.Text.RegularExpressions;
using SmartParking.IoTService.Application.Assistant.Guest;

namespace SmartParking.IoTService.Application.Assistant.Knowledge;

internal static class KnowledgeChatRefundReply
{
    internal static GuestReply? Reply(Guid id, string question, string language, PublicKnowledge knowledge)
    {
        var article = knowledge.Articles.FirstOrDefault(a => a.Id == "cancellation-refund-guide");
        if (article is null || KnowledgeChatPolicyFacts.OtherRefundScope(question)) return null;
        var en = language == "en";
        var text = KnowledgeChatPolicyFacts.Normalize(question);
        var mentionsNoShow = Regex.IsMatch(text, @"\b(?:no[ -]show|khong den|vang mat|do not (?:show up|arrive)|don t (?:show up|arrive))\b");
        var cancellation = KnowledgeChatPolicyFacts.IsCancellationQuestion(question);
        // Mixed alternatives and a negated cancellation are not one voluntary-refund scenario.
        if (KnowledgeChatPolicyFacts.NegatedCancellation(question) ||
            mentionsNoShow && cancellation && !Regex.IsMatch(text, @"\b(?:de (?:khong bi|tranh)|to avoid(?: being)?) no[ -]show\b")) return null;
        string? reply = null;
        if (!cancellation && mentionsNoShow &&
            !Regex.IsMatch(text, @"\b(?:thong bao|notification|dung sai|den tre|den muon|sau gio bat dau|tolerance|arrive late|after the start)\b") &&
            Regex.Match(KnowledgeChatPolicyFacts.Normalize(article.Vi), @"no[ -]show hoan (?<rate>\d+)%") is { Success: true } noShow)
        {
            var rate = noShow.Groups["rate"].Value;
            reply = en
                ? $"The default no-show refund is {rate}%. NO_SHOW means absence after the applicable arrival deadline without authoritative evidence of an on-time arrival; an expired unpaid order is a separate state. Each facility can configure its defaults; the actual refund depends on accepted terms and verification."
                : $"No-show được hoàn {rate}% theo mức mặc định. NO_SHOW là vắng mặt sau hạn đến áp dụng khi không có bằng chứng có thẩm quyền đã đến đúng hạn; khác với hết hạn đơn chưa thanh toán. Mỗi bãi có thể cấu hình mức mặc định; khoản hoàn thực tế theo điều khoản đã chấp nhận và xác minh.";
        }
        else if (KnowledgeChatPolicyFacts.HasSingleDuration(question) &&
            KnowledgeChatPolicyFacts.Compute(question, null, language, knowledge) is { Count: 1 } facts)
        {
            reply = facts[0].Text + (en
                ? ". The actual refund is based on the eligible amount collected, accepted terms and verification."
                : ". Khoản hoàn thực tế tính trên số tiền đủ điều kiện đã thực thu, theo điều khoản đã chấp nhận và xác minh.");
        }
        if (reply is null) return null;
        var body = en && !string.IsNullOrWhiteSpace(article.En) ? article.En : article.Vi;
        return new(id, "knowledge", "answered", reply,
            [new(article.Id, knowledge.Version, en && body == article.En ? "en" : "vi",
                en ? article.TitleEn : article.TitleVi, body)], [], []);
    }
}
