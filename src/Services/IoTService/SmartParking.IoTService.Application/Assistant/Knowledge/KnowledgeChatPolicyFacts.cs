using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using SmartParking.IoTService.Application.Assistant.Guest;

namespace SmartParking.IoTService.Application.Assistant.Knowledge;

// SPARK-273 TI: the voluntary-cancellation refund tier for each lead time stated in the question, computed from the
// tier table of the active publication, so the model does not have to place a duration between bounds itself.
// Scope: a reservation cancelled by the customer before the booked start. A question about a monthly/annual pass,
// a duration after the start, and a sentence that describes the facility cancelling or failing to serve get no fact.
internal static partial class KnowledgeChatPolicyFacts
{
    private const int MaximumFacts = 4;
    internal static bool HasSingleDuration(string question) => Duration().Matches(Normalize(question)).Count == 1;
    internal static bool OtherRefundScope(string question) => Pass().IsMatch(Normalize(question)) ||
        OtherCanceller().IsMatch(Normalize(question));
    internal static bool IsCancellationQuestion(string question) => Cancellation().IsMatch(Normalize(question));
    internal static bool NegatedCancellation(string question) => Regex.IsMatch(Normalize(question),
        @"\b(?:khong(?: (?:tu|muon|the|dinh|can|nen)){0,3} huy|do not(?: want to| need to| intend to)? cancel|don t(?: want to)? cancel|can(?:not| t) cancel|not cancel\w*)\b");
    private static readonly ConditionalWeakTable<PublicKnowledge, RefundBandTableCacheEntry> Tables = new();

    // Exactly one distinct table across every published body, or none.
    internal static RefundBandTable? Table(PublicKnowledge knowledge) => Tables.GetValue(knowledge, corpus =>
    {
        var found = corpus.Articles.SelectMany(article => new[] { article.Vi, article.En })
            .Where(body => !string.IsNullOrWhiteSpace(body))
            .Select(body => PublishedFaqPassages.ReadRefundBands(body, prose: true))
            .OfType<RefundBandTable>().Distinct().Take(2).ToArray();
        return new RefundBandTableCacheEntry(found.Length == 1 ? found[0] : null);
    }).Table;

    // The latest question carries the lead times. A follow-up without a cancellation word ("and 40 minutes?")
    // borrows the cancellation context of the previous question when that question stated a lead time itself.
    internal static IReadOnlyList<RefundTierFact> Compute(string question, string? previousQuestion, string language,
        PublicKnowledge knowledge)
    {
        if (Table(knowledge) is not { } table) return [];
        var text = Normalize(question);
        if (Pass().IsMatch(text) || NegatedCancellation(question)) return [];
        var followUp = false;
        if (!Cancellation().IsMatch(text))
        {
            if (previousQuestion is null) return [];
            var previous = Normalize(previousQuestion);
            if (!Cancellation().IsMatch(previous) || Pass().IsMatch(previous) || LeadTimes(previous, false).Count == 0)
                return [];
            // Only a short follow-up about the duration itself ("còn 40 phút thì sao?"), not another policy topic.
            if (text.Length > 60 || OtherDurationTopic().IsMatch(text)) return [];
            followUp = true;
        }

        var english = language == "en";
        return LeadTimes(text, followUp).Distinct().Take(MaximumFacts)
            .Select(minutes => new RefundTierFact(minutes, table.RateFor(minutes), Describe(minutes, table, english))).ToArray();
    }

    private static string Describe(int minutes, RefundBandTable table, bool english)
    {
        var unit = english ? "minutes" : "phút";
        var bound = minutes >= table.Full ? $"t ≥ {table.Full} {unit}"
            : minutes >= table.Partial ? $"{table.Partial} ≤ t < {table.Full} {unit}" : $"t < {table.Partial} {unit}";
        var rate = table.RateFor(minutes);
        return english
            ? $"Voluntary reservation cancellation {minutes} minutes before the start: {rate}% tier (bound {bound}; a default each facility can configure)"
            : $"Tự nguyện hủy reservation trước giờ bắt đầu {minutes} phút: bậc {rate}% (biên {bound}; mức mặc định, mỗi bãi có thể cấu hình)";
    }

    private static List<int> LeadTimes(string text, bool followUp)
    {
        var result = new List<int>();
        foreach (var sentence in Sentence().Split(text))
        {
            // A facility, an owner, an admin or the system cancelling, failing to serve or lacking a substitute
            // follows another rule; so does a passive cancellation whose canceller is unknown.
            if (OtherCanceller().IsMatch(sentence) && !Voluntary().IsMatch(sentence)) continue;
            var durations = Duration().Matches(sentence).ToArray();
            var accepted = new bool[durations.Length];
            var rejected = new bool[durations.Length];
            for (var i = 0; i < durations.Length; i++)
            {
                var before = sentence[..durations[i].Index];
                var after = sentence[(durations[i].Index + durations[i].Length)..];
                // "under 15 minutes" or "30 minutes or more" is a range, not the user's lead time. A clock time
                // ("before 8 giờ 50", "14h45") is not a lead time either: "giờ" and "h" count only before "trước/before".
                rejected[i] = BoundBefore().IsMatch(before) || BoundAfter().IsMatch(after) ||
                    durations[i].Groups["ch"].Success || ClockLike(durations[i]) && !LeadAfter().IsMatch(after);
                accepted[i] = !rejected[i] && (LeadBefore().IsMatch(before) || LeadAfter().IsMatch(after) ||
                    followUp && !AfterStartBefore().IsMatch(before) && !AfterStartAfter().IsMatch(after));
            }
            // "before 14, 20 or 40 minutes": a list joined to an accepted lead time shares its meaning. A bare comma
            // carries it to the right only, or to the left inside a list that has a conjunction ("14, 20 or 40").
            var joins = new string?[Math.Max(durations.Length - 1, 0)];
            for (var i = 0; i + 1 < durations.Length; i++)
            {
                var gap = sentence[(durations[i].Index + durations[i].Length)..durations[i + 1].Index];
                joins[i] = !ListJoin().IsMatch(gap) ? null : Conjunction().IsMatch(gap) ? "conj" : "comma";
            }
            bool InList(int i) => i > 0 && joins[i - 1] == "conj" || i < joins.Length && joins[i] == "conj";
            for (var changed = true; changed;)
            {
                changed = false;
                for (var i = 0; i + 1 < durations.Length; i++)
                {
                    if (joins[i] is null || accepted[i] == accepted[i + 1] || rejected[i] || rejected[i + 1]) continue;
                    if (accepted[i + 1] && joins[i] == "comma" && !InList(i + 1)) continue;
                    accepted[i] = accepted[i + 1] = changed = true;
                }
            }
            for (var i = 0; i < durations.Length; i++)
                if (accepted[i] && Minutes(durations[i]) is { } minutes) result.Add(minutes);
        }
        return result;
    }

    // "N giờ", "Nh" and "một giờ" also name a time of day.
    private static bool ClockLike(Match duration) =>
        duration.Groups["h"].Success && duration.Groups["hu"].Value is "gio" or "h" ||
        (duration.Groups["hour"].Success || duration.Groups["hourHalf"].Success) && duration.Value.Contains("gio");

    private static int? Minutes(Match duration)
    {
        if (duration.Groups["ch"].Success) return null;
        if (duration.Groups["quarter"].Success) return 15;
        if (duration.Groups["half"].Success) return 30;
        if (duration.Groups["threeQuarters"].Success) return 45;
        if (duration.Groups["hourHalf"].Success) return 90;
        if (duration.Groups["hour"].Success) return 60;
        if (duration.Groups["w"].Success) return WordNumber(duration.Groups["w"].Value);
        if (duration.Groups["h"].Success)
            return int.Parse(duration.Groups["h"].Value) * 60 + (duration.Groups["ruoi"].Success ? 30 :
                duration.Groups["hm"].Success ? int.Parse(duration.Groups["hm"].Value) : 0);
        var minutes = int.Parse(duration.Groups["m"].Value);
        return minutes <= 10080 ? minutes : null;
    }

    private static readonly Dictionary<string, int> Units = new(StringComparer.Ordinal)
    {
        ["zero"] = 0, ["one"] = 1, ["two"] = 2, ["three"] = 3, ["four"] = 4, ["five"] = 5, ["six"] = 6, ["seven"] = 7,
        ["eight"] = 8, ["nine"] = 9, ["ten"] = 10, ["eleven"] = 11, ["twelve"] = 12, ["thirteen"] = 13, ["fourteen"] = 14,
        ["fifteen"] = 15, ["sixteen"] = 16, ["seventeen"] = 17, ["eighteen"] = 18, ["nineteen"] = 19, ["twenty"] = 20,
        ["thirty"] = 30, ["forty"] = 40, ["fifty"] = 50, ["sixty"] = 60,
        ["mot"] = 1, ["hai"] = 2, ["ba"] = 3, ["bon"] = 4, ["tu"] = 4, ["nam"] = 5, ["lam"] = 5, ["sau"] = 6, ["bay"] = 7,
        ["tam"] = 8, ["chin"] = 9
    };

    // "twenty-five", "mười lăm" (muoi lam), "hai mươi tư" (hai muoi tu): tens word, then an optional unit word.
    private static int WordNumber(string words)
    {
        var parts = words.Split([' ', '-'], StringSplitOptions.RemoveEmptyEntries);
        if (parts[0] == "muoi") return 10 + (parts.Length > 1 ? Units[parts[1]] : 0);
        if (parts.Length > 1 && parts[1] == "muoi") return Units[parts[0]] * 10 + (parts.Length > 2 ? Units[parts[2]] : 0);
        return parts.Sum(part => Units[part]);
    }

    // The first fact whose duration the reply ties only to other percentages, or null. A sentence that names the
    // duration as the user's case (not as a tier bound) decides; otherwise any clause naming it as a bound does.
    // Only explicit percentages are compared; a reply that states no percentage for the duration is not checked.
    internal static RefundTierFact? Mismatch(string reply, IReadOnlyList<RefundTierFact> facts)
    {
        if (facts.Count == 0) return null;
        var text = Normalize(reply);
        var sentences = Sentence().Split(text);
        // A reply may silently substitute another exact lead time while keeping a plausible percentage.
        if (LeadTimes(text, false).Any(minutes => facts.All(fact => fact.Minutes != minutes))) return facts[0];
        foreach (var fact in facts)
        {
            var mention = MentionPattern(fact.Minutes);
            var claimed = new List<HashSet<int>>();
            var bounded = new List<HashSet<int>>();
            foreach (var sentence in sentences)
            {
                var mentions = mention.Matches(sentence).ToArray();
                if (mentions.Length == 0) continue;
                if (mentions.Any(match => !IsBound(sentence, match)) && Percents(sentence) is { Count: > 0 } stated)
                    claimed.Add(stated);
                var before = bounded.Count;
                foreach (var clause in Clause().Split(sentence))
                    if (mention.IsMatch(clause) && Percents(clause) is { Count: > 0 } clauseStated)
                        bounded.Add(clauseStated);
                // "under 15 minutes, the refund is 0%": the tier and its rate sit in different clauses.
                if (bounded.Count == before && Percents(sentence) is { Count: > 0 } sentenceStated)
                    bounded.Add(sentenceStated);
            }
            var decisive = claimed.Count > 0 ? claimed : bounded;
            if (decisive.Count > 0 && !decisive.Any(stated => stated.Contains(fact.Rate))) return fact;
        }
        return null;
    }

    private static Regex MentionPattern(int minutes)
    {
        var hours = minutes > 0 && minutes % 60 == 0
            ? $@"|{minutes / 60}\s*(?:gio|tieng|h|hours?|hrs?)(?![\p{{L}}\p{{N}}])" : "";
        // The worded forms Duration reads.
        hours += minutes switch
        {
            15 => "|(?:a|one) quarter of an hour|mot phan tu (?:gio|tieng)",
            30 => "|nua (?:gio|tieng)|half an hour",
            45 => "|three quarters of an hour",
            60 => "|mot (?:gio|tieng)(?! ruoi)|(?<!of )an hour(?! and)|one hour",
            90 => "|an hour and a half|one and a half hours?|mot (?:gio|tieng) ruoi",
            _ => ""
        };
        return new Regex($@"(?<![\p{{N}}.,])(?:{minutes}\s*(?:phut|p|minutes?|mins?)(?![\p{{L}}\p{{N}}])|" +
            $@"(?<range>{minutes}\s*(?:den|toi|to|-|–)\s*(?:duoi\s+|under\s+|less than\s+)?[0-9]{{1,6}}\s*(?:phut|minutes?))" +
            hours + ")", RegexOptions.CultureInvariant);
    }

    private static bool IsBound(string sentence, Match mention) =>
        mention.Groups["range"].Success || BoundBefore().IsMatch(sentence[..mention.Index]) ||
        BoundAfter().IsMatch(sentence[(mention.Index + mention.Length)..]);

    // A percentage the reply rules out ("does not reach the 100% tier", "không đạt mức 100%") is not a claim.
    private static HashSet<int> Percents(string text) => Percent().Matches(text)
        .Where(match => !NegatedTier().IsMatch(text[Math.Max(0, match.Index - 30)..match.Index]))
        .Select(match => int.Parse(match.Groups["n"].Value)).Where(value => value <= 100).ToHashSet();

    // Lowercase, without Vietnamese marks, keeping the punctuation that separates sentences, clauses and ranges.
    internal static string Normalize(string value)
    {
        var decomposed = value.ToLowerInvariant().Replace('đ', 'd').Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) builder.Append(c);
        return Whitespace().Replace(Unkept().Replace(builder.ToString().Normalize(NormalizationForm.FormC), " "), " ").Trim();
    }

    [GeneratedRegex(@"[^\p{L}\p{N}%<>≤≥.,;!?\n–-]+")]
    private static partial Regex Unkept();

    [GeneratedRegex(@"[ \t]+")]
    private static partial Regex Whitespace();

    [GeneratedRegex(@"(?<![\p{N}])[.!?\n]+(?![\p{N}])")]
    private static partial Regex Sentence();

    [GeneratedRegex(@"[,;]")]
    private static partial Regex Clause();

    [GeneratedRegex(@"(?<![\p{L}\p{N}.,])(?:(?<ch>[0-9]{1,2})h(?<cm>[0-9]{2})|(?<h>[0-9]{1,2})\s*(?<hu>gio|tieng|h|hours?|hrs?)(?:\s+(?<ruoi>ruoi)|\s*(?:va\s+|and\s+)?(?<hm>[0-9]{1,2})\s*(?:phut|p|minutes?|mins?))?|(?<m>[0-9]{1,5})\s*(?:phut|p|minutes?|mins?)|(?<quarter>(?:a|one) quarter of an hour|mot phan tu (?:gio|tieng))|(?<threeQuarters>three quarters of an hour)|(?<hourHalf>an hour and a half|one and a half hours?|mot (?:gio|tieng) ruoi)|(?<half>nua (?:gio|tieng)|half an hour)|(?<!of )(?<hour>mot (?:gio|tieng)|an hour|one hour)|(?<w>(?:twenty|thirty|forty|fifty|sixty)(?:[- ](?:one|two|three|four|five|six|seven|eight|nine))?|zero|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|thirteen|fourteen|fifteen|sixteen|seventeen|eighteen|nineteen|(?:hai|ba|bon|nam|sau|bay|tam|chin) muoi(?: (?:mot|hai|ba|bon|tu|lam|nam|sau|bay|tam|chin))?|muoi(?: (?:mot|hai|ba|bon|lam|nam|sau|bay|tam|chin))?|mot|hai|ba|bon|nam|sau|bay|tam|chin)\s*(?:phut|minutes?|mins?))(?![\p{L}\p{N}])", RegexOptions.CultureInvariant)]
    private static partial Regex Duration();

    [GeneratedRegex(@"(?:\btruoc|\bcon(?: lai)?|\bwith|\bleaving)\s+(?:(?:gio|luc|khung gio|thoi diem) (?:bat dau|vao(?: bai)?|den|hen|da hen)\s+)?(?:(?:dung|chi|khoang|chung|tam|exactly|about|around|just|only|con|it nhat)\s+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex LeadBefore();

    [GeneratedRegex(@"^\s*(?:nua\s+)?(?:truoc|before|prior|early|ahead|beforehand|in advance|to spare|left|remaining|still left|to go|until|moi (?:toi|den)|la (?:toi|den))\b", RegexOptions.CultureInvariant)]
    private static partial Regex LeadAfter();

    [GeneratedRegex(@"(?:\bsau|\bafter|\btre|\bmuon|\blate by|\bqua)\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex AfterStartBefore();

    [GeneratedRegex(@"^\s*(?:sau|after|late|tre|muon|qua gio)\b", RegexOptions.CultureInvariant)]
    private static partial Regex AfterStartAfter();

    [GeneratedRegex(@"^\s*(?:,\s*)?(?:(?:va|hoac|hay|or|and|vs)\s*)?(?:,|;|/)?\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex ListJoin();

    [GeneratedRegex(@"\b(?:va|hoac|hay|or|and|vs)\b|/", RegexOptions.CultureInvariant)]
    private static partial Regex Conjunction();

    [GeneratedRegex(@"\b(?:toi thieu|toi da|mien phi|dat truoc|gia han|thoi luong|nguong|tre|muon|qua gio|grace|minimum|maximum|free|advance|extend\w*|late|duration|overstay\w*)\b", RegexOptions.CultureInvariant)]
    private static partial Regex OtherDurationTopic();

    [GeneratedRegex(@"\b(?:huy|cancel\w*|call(?:s|ed|ing)? off|back(?:s|ed|ing)? out|give up|gives up|giving up|withdraw\w*|thoi giu cho)\b", RegexOptions.CultureInvariant)]
    private static partial Regex Cancellation();

    [GeneratedRegex(@"\b(?:goi (?:thang|nam)|ve (?:thang|nam)|the (?:thang|nam)|monthly|annual|yearly|subscription|pass(?:es)?)\b", RegexOptions.CultureInvariant)]
    private static partial Regex Pass();

    [GeneratedRegex(@"\b(?:(?:chu bai|owner|admin|quan tri(?: vien)?|he thong|smartpark|operator|nhan vien(?: van hanh)?|staff|the system|the platform)(?: da| bi| phai)? (?:huy|cancel\w*|call(?:s|ed)? off)|(?:was|were|got|gets|been|is) (?:cancel\w*|called off)|bai(?: xe| do xe| giu xe)? (?:huy|phai huy|da huy|bao huy|khong|het|dong|tam dong|ngung)|khong (?:the )?(?:cung cap|phuc vu|bo tri)|khong co (?:phuong an|cho thay the|o thay the)|bi huy|(?:facility|garage|lot|car park|operator) (?:cancel\w*|cannot|can t|could not|couldn t|is unable|was unable|is closed|closes|is full)|no (?:compatible|suitable|usable) (?:alternative|substitute|option))\b", RegexOptions.CultureInvariant)]
    private static partial Regex OtherCanceller();

    [GeneratedRegex(@"\b(?:tu nguyen|tu huy|chu dong huy|(?:toi|minh|em|khach(?: hang)?|tai xe|nguoi lai|chu xe|nguoi dat|ban) (?:muon |tu |chu dong |xin |da |se )?huy|voluntar\w*|(?:i|we|you|driver|customer) (?:cancel|cancels|cancelled|canceled|call off|calls off))\b|^\s*(?:neu\s+)?huy\b|^\s*(?:if i )?cancel(?:ling|ing)?\b", RegexOptions.CultureInvariant)]
    private static partial Regex Voluntary();

    [GeneratedRegex(@"(?:\btu|\bduoi|\bfrom|\bunder|less than|at least|\bit nhat|\btoi thieu|\bhon|more than|<|≤|≥|>)\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex BoundBefore();

    [GeneratedRegex(@"^\s*(?:tro len|or more|or longer|or above|tro xuong|or less)\b", RegexOptions.CultureInvariant)]
    private static partial Regex BoundAfter();

    [GeneratedRegex(@"(?<![\p{N}.,])(?<n>[0-9]{1,3})\s*(?:%|phan tram|percent)", RegexOptions.CultureInvariant)]
    private static partial Regex Percent();

    [GeneratedRegex(@"\b(?:(?:khong|chua) (?:dat|thuoc|phai|duoc ap dung)|not (?:reach|reaching|in|the|get|qualify for)|does not|doesn t|do not|don t|instead of|thay vi|rather than|chu khong)\b", RegexOptions.CultureInvariant)]
    private static partial Regex NegatedTier();
}
