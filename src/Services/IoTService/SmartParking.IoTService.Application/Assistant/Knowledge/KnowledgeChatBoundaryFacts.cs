using System.Text.RegularExpressions;
using SmartParking.IoTService.Application.Assistant.Chat;
using SmartParking.IoTService.Application.Assistant.Guest;

namespace SmartParking.IoTService.Application.Assistant.Knowledge;

// SPARK-273 TJ Mục 4: computed facts for "exactly at the deadline" questions outside the refund tiers. A fact is added
// only when (1) the question explicitly asks about the exact deadline moment, (2) it is about one of the topics below,
// and (3) the published article still states that boundary rule. Ranges, clock times without a deadline word and
// yearly passes get no fact: the model then reasons from the article alone.
// SPARK-273 TK Mục 1a: one rule needs no exact-moment wording: a late-arrival question that says the tolerance is off
// gets the entitlement-until-end-time fact (the model used to also require arriving by the start time).
internal static partial class KnowledgeChatBoundaryFacts
{
    // Evidence: every published rule sentence the fact restates, normalized (no marks, lower case), separated by "|".
    private static readonly (string Topic, string ArticleId, string Evidence, string Vi, string En)[] Rules =
    [
        ("pass", "monthly-yearly-guide",
            "hoan tat truoc han ap dung; dung bang han la tre|lay moc som hon giua han do va gio bat dau ky|" +
            "nhung quyen duoc ghi nhan tai han hoac sau han, goi thang chua duoc kich hoat theo don do va can doi soat hoac hoan",
            "Kích hoạt gói tháng: xác minh đủ tiền và ghi nhận quyền phải hoàn tất trước hạn áp dụng; đúng bằng hạn là trễ. Hạn: mua " +
            "bắt đầu ngay là lúc tạo đơn cộng thời hạn giữ có hiệu lực; mua cho kỳ tương lai hoặc gia hạn là mốc sớm hơn giữa hạn đó " +
            "và giờ bắt đầu kỳ. Đã trả kịp nhưng quyền được ghi nhận tại hạn hoặc sau hạn: gói chưa kích hoạt theo đơn đó, cần đối soát hoặc hoàn.",
            "Monthly pass activation: payment verification and entitlement recording must complete before the applicable deadline; " +
            "exactly at the deadline is late. Deadline: for an immediate start, order creation plus the effective hold time; for a " +
            "future period or a renewal, the earlier of that and the period start. Paid in time but entitlement recorded at or after " +
            "the deadline: the pass is not activated by that order and needs reconciliation or a refund."),
        ("alternate", "allocation-alternative-guide", "chap nhan truoc han hien thi. dung bang han la het han",
            "Đề nghị chỗ thay thế: phải chấp nhận trước hạn hiển thị; chấp nhận đúng bằng hạn là đã hết hạn.",
            "Alternate space offer: it must be accepted before the displayed deadline; accepting exactly at the deadline means the " +
            "offer has expired."),
        // The arrival rule is the opposite boundary: the deadline moment itself still counts as on time.
        ("arrival", "arrival-and-no-show-guide",
            "den dung han hoac truoc han duoc tinh la dung gio|chi co the ket luan vang mat (no_show) sau han ap dung",
            "Đến trễ: đến đúng hạn đến áp dụng hoặc trước hạn được tính là đúng giờ; chỉ kết luận vắng mặt (NO_SHOW) sau hạn áp dụng " +
            "và khi không có bằng chứng có thẩm quyền cho thấy đã đến đúng hạn.",
            "Late arrival: arriving exactly at the applicable arrival deadline, or before it, counts as on time; NO_SHOW applies only " +
            "after that deadline and only without authoritative evidence of a timely arrival."),
        ("arrival-off", "arrival-and-no-show-guide",
            "khi tat dung sai, quyen cua dat cho con den gio ket thuc|chi co the ket luan vang mat (no_show) sau han ap dung",
            "Khi tắt dung sai đến trễ: quyền của đặt chỗ còn đến giờ kết thúc; không yêu cầu đến trước hoặc đúng giờ bắt đầu, và " +
            "chưa thể kết luận vắng mặt trước giờ kết thúc. Chỉ kết luận vắng mặt (NO_SHOW) sau hạn áp dụng và khi không có bằng " +
            "chứng có thẩm quyền cho thấy đã đến đúng hạn. Xem hạn đến và trạng thái trong chi tiết đặt chỗ.",
            "Late-arrival tolerance off: the booking's entitlement lasts until its end time; arriving before or at the start time " +
            "is not required, and a no-show cannot be concluded before the end time. NO_SHOW applies only after the applicable " +
            "deadline and only without authoritative evidence of a timely arrival. Check the arrival deadline and status in the " +
            "booking details.")
    ];

    internal static IReadOnlyList<string> Compute(string question, string language, PublicKnowledge knowledge)
    {
        var text = ReadTools.Normalize(question);
        var exact = ExactDeadline().IsMatch(text);
        var english = language == "en";
        var facts = new List<string>(Rules.Length);
        foreach (var rule in Rules)
        {
            if (!Matches(rule.Topic, text, exact)) continue;
            var article = knowledge.Articles.FirstOrDefault(candidate => candidate.Id == rule.ArticleId);
            if (article is null) continue;
            var published = Whitespace().Replace(ReadTools.Normalize(article.Vi), " ");
            if (!rule.Evidence.Split('|').All(sentence => published.Contains(sentence, StringComparison.Ordinal))) continue;
            facts.Add(english ? rule.En : rule.Vi);
        }
        return facts;
    }

    private static bool Matches(string topic, string text, bool exact) => topic switch
    {
        // Tolerance off: the switch itself is the topic; "grace"/"buffer"/"khoảng đệm" also name the free parking
        // threshold, so those need an arrival or lateness word.
        "arrival-off" => ToleranceOffArrival(text),
        // Yearly passes have their own terms: only a monthly pass gets the fact.
        "pass" => exact && MonthlyPass().IsMatch(text) && PassStep().IsMatch(text),
        "alternate" => exact && Alternate().IsMatch(text) && Accept().IsMatch(text),
        // With the tolerance off, the arrival-off fact already carries the deadline rule (review R1: no duplicate).
        _ => exact && Arrival().IsMatch(text) && Lateness().IsMatch(text) && !ToleranceOffArrival(text)
    };

    private static bool ToleranceOffArrival(string text) => ToleranceOff().IsMatch(text) &&
        (ToleranceWord().IsMatch(text) || Arrival().IsMatch(text) || ArrivalLateness().IsMatch(text));

    // Exact-moment wording only. Bare "dung han" / "bang han" mean "in time" ("trả đúng hạn") and are not parsed.
    [GeneratedRegex(
        @"(?<!\b(?:ap|su) )\bdung (?:bang han|han chot|moc han|(?:vao |ngay )?(?:luc|thoi diem|gio) (?:het han|toi han|den han))\b(?! (?:muc|che))|" +
        @"\btrung (?:voi )?(?:thoi diem|luc) (?:het han|toi han)\b|\bngay (?:luc|khi|thoi diem) (?:het han|toi han|den han)\b|" +
        @"\b(?:exactly|right|precisely) (?:at|on|when) (?:the )?(?:deadline|cutoff|cut-off|expiry|expiration|due time|time limit)\b|" +
        @"\bat the (?:exact |very |same )?(?:moment|minute|second|time) (?:it|the offer|the hold|the deadline|the window|the grace period|the tolerance) (?:expires|ends|runs out|closes)\b|" +
        @"\bexactly when (?:it|the offer|the hold|the deadline|the window|the grace period|the tolerance) (?:expires|ends|runs out|closes)\b",
        RegexOptions.CultureInvariant)]
    private static partial Regex ExactDeadline();

    [GeneratedRegex(@"\b(?:goi thang|ve thang|the thang|monthly (?:pass|plan|subscription|parking)|month pass)\b", RegexOptions.CultureInvariant)]
    private static partial Regex MonthlyPass();

    [GeneratedRegex(@"\b(?:kich hoat|ghi nhan|thanh toan|tra tien|xac minh|mua|gia han|activat\w*|record\w*|pay\w*|verif\w*|purchas\w*|buy\w*|renew\w*)\b",
        RegexOptions.CultureInvariant)]
    private static partial Regex PassStep();

    [GeneratedRegex(@"\b(?:(?:cho|o|vi tri|phuong an) thay the|alternat\w* (?:space|spot|slot|bay|offer)|replacement (?:space|spot|slot)|reallocat\w*|phan lai)\b",
        RegexOptions.CultureInvariant)]
    private static partial Regex Alternate();

    [GeneratedRegex(@"\b(?:chap nhan|dong y|xac nhan|accept\w*|confirm\w*)\b", RegexOptions.CultureInvariant)]
    private static partial Regex Accept();

    // "toi" (tôi/tới) and a lone "den" (đến hạn, liên quan đến) are not arrival words without what follows; "muon"
    // is also "muốn", so "đến muộn" is left to the article (no fact).
    [GeneratedRegex(@"\b(?:den|toi) (?:bai|noi|cong|tre|sau gio|dung gio)\b|\b(?:co mat|vao bai|arriv\w*|show(?:ing|s)? up|turn(?:ing|s)? up|check(?:ing|s)? in|get(?:ting)? there)\b",
        RegexOptions.CultureInvariant)]
    private static partial Regex Arrival();

    [GeneratedRegex(@"\b(?:tre|dung sai|khoang dem|no.?show|vang mat|late|lateness|tolerance|grace|after the start|sau gio (?:bat dau|hen))\b",
        RegexOptions.CultureInvariant)]
    private static partial Regex Lateness();

    // "tắt / bỏ / không bật dung sai", "dung sai đã tắt", "tolerance is off", "no grace period", "without the buffer".
    [GeneratedRegex(
        @"\b(?<!tom )(?:tat|bo|ngung|chua bat|khong (?:bat|co|ap dung|dung|con)|vo hieu(?: hoa)?)(?: (?:che do|chinh sach|cau hinh|tinh nang|cai dat))? (?:dung sai|khoang dem|thoi gian (?:an han|dem))\b|" +
        @"\b(?:dung sai|khoang dem)(?: (?:den tre|di tre))? (?:(?:bi|da|duoc|dang|van) )*(?:tat|bo|ngung|vo hieu)\b|" +
        @"\bdung sai(?: (?:den tre|di tre))? (?:bang|la|=) 0\b|" +
        @"\b(?:turn(?:s|ed|ing)? off|switch(?:es|ed|ing)? off|disabl\w*|remov\w*|without|no|drop\w*)(?: the| a| any)?(?: late.arrival)? (?:tolerance|grace period|grace|buffer)\b|" +
        @"\b(?:tolerance|grace period|buffer) (?:is |was |gets |got |has been |is turned |is switched )?(?:off|disabled|removed|turned off|switched off)\b",
        RegexOptions.CultureInvariant)]
    private static partial Regex ToleranceOff();

    // The Knowledge names the late-arrival switch "dung sai đến trễ" (tolerance); only that word stands alone.
    [GeneratedRegex(@"\b(?:dung sai|tolerance)\b", RegexOptions.CultureInvariant)]
    private static partial Regex ToleranceWord();

    // No bare "late": "leave late" is an overstay question; "arrive late" is already an Arrival word.
    [GeneratedRegex(@"\b(?:den tre|di tre|tre gio|no.?show|vang mat|late arrival)\b", RegexOptions.CultureInvariant)]
    private static partial Regex ArrivalLateness();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
