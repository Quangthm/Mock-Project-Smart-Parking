using System.Text.RegularExpressions;

namespace SmartParking.IoTService.Application.Assistant.Guest;

public static partial class AnswerLanguage
{
    private static readonly HashSet<string> Vietnamese = new(StringComparer.OrdinalIgnoreCase)
    {
        "xin", "chao", "toi", "ban", "cua", "la", "gi", "cach", "the", "nao", "xe", "bai",
        "dat", "cho", "lich", "thanh", "toan", "khong", "duoc", "may", "ngay", "mai", "tim",
        "bao", "nhieu", "tro", "cam", "noi", "ro", "hon", "giai", "thich", "them",
        "tom", "tat", "gioi", "han", "ly", "huong", "dan", "hoan", "tien", "loai", "nhu", "gan", "trong", "goi"
    };

    private static readonly HashSet<string> English = new(StringComparer.OrdinalIgnoreCase)
    {
        "hello", "hi", "what", "how", "when", "where", "which", "who", "why", "is", "are", "does", "my", "the", "can",
        "please", "parking", "vehicle", "vehicles", "reservation", "reservations", "booking", "payment",
        "find", "tomorrow", "today", "support", "tell", "more", "explain", "thank", "thanks",
        "refund", "guidance", "assistant", "limitations", "near", "nearby", "availability", "password",
        "types", "lost", "reserve", "prebook", "summarize", "summarise", "recap", "summary",
        "should", "would", "whether", "distance", "driving", "display", "recorded", "confirm",
        "for", "through", "from", "this", "that", "they", "their", "with", "without", "before", "after"
    };

    public static string Detect(string message, string fallback = "vi")
    {
        if (Requested(message) is { } requested) return requested;
        var vi = HasVietnameseMarks(message) ? 1 : 0;
        var en = 0;
        foreach (Match word in Word().Matches(message))
        {
            if (Vietnamese.Contains(PublicFaqRetrieval.Normalize(word.Value))) vi++;
            if (English.Contains(word.Value)) en++;
        }
        return vi == en ? fallback : vi > en ? "vi" : "en";
    }

    // SPARK-273 TJ: language of the llm answer. Function words only, so English screen labels in a Vietnamese
    // sentence ("Booking → Current booking nằm ở đâu?") do not make it English. Every word with Vietnamese marks counts
    // for Vietnamese, as do common unmarked Vietnamese words ("huy truoc 20 phut"). Null when neither side wins.
    private static readonly HashSet<string> EnglishFunction = new(StringComparer.OrdinalIgnoreCase)
    {
        "what", "how", "where", "when", "which", "who", "why", "whether", "is", "are", "was", "were", "be", "been",
        "do", "does", "did", "can", "could", "may", "might", "must", "should", "would", "will", "shall",
        "i", "me", "my", "mine", "you", "your", "we", "our", "us", "they", "their", "them", "it", "its",
        "he", "she", "his", "her", "a", "an", "the", "this", "that", "these", "those", "there", "here",
        "to", "of", "for", "from", "with", "without", "about", "into", "at", "by", "if", "then", "than", "and", "or",
        "but", "not", "no", "yes", "so", "because", "after", "before", "until", "still", "also", "only", "just",
        "any", "some", "all", "each", "every", "other", "another", "get", "got", "have", "has", "had", "need",
        "want", "please", "thanks", "thank", "hello", "hi", "am", "being", "doing", "much", "many", "more", "most",
        "very", "too", "again", "already", "yet", "minutes", "minute", "hours", "hour", "days", "money", "late", "early",
        "happens", "happen", "in", "on", "near", "nearby", "tonight", "today", "tomorrow", "cost", "costs", "price", "fee",
        "fees", "car", "cars", "lot", "lots", "airport", "space", "spaces", "spot"
    };

    private static readonly HashSet<string> VietnameseUnmarked = new(StringComparer.OrdinalIgnoreCase)
    {
        "toi", "minh", "ban", "em", "anh", "chi", "tui", "chung", "ho", "cua", "la", "gi", "nao", "sao", "dau",
        "khong", "ko", "k", "duoc", "dc", "co", "chua", "roi", "da", "dang", "se", "bi", "thi", "neu", "va", "voi",
        "nhu", "nhung", "hay", "hoac", "vay", "nhe", "nha", "a", "u", "oi", "muon", "can", "phai", "nen",
        "lam", "xem", "tim", "o", "trong", "ngoai", "truoc", "sau", "khi", "luc", "gio", "phut", "ngay", "thang",
        "nam", "tien", "hoan", "huy", "dat", "cho", "xe", "bai", "gui", "lay", "tra", "bao", "nhieu", "mot", "hai",
        "ba", "bon", "dung", "het", "han", "tre", "som", "den", "di", "ve", "ra", "vao", "len", "xuong",
        "the", "nay", "kia", "do", "day", "cai", "con", "goi", "lich", "thanh", "toan", "giup", "dum",
        "phi", "gia", "lau", "tai", "khoan", "mat", "khau", "noi", "cach", "bien"
    };

    // English words that are also unmarked Vietnamese words; they count for the side that already leads.
    private static readonly HashSet<string> Shared = new(StringComparer.OrdinalIgnoreCase)
    {
        "a", "an", "can", "do", "the", "me", "ban", "to", "ho", "u", "o", "k", "chi", "con", "nam", "hai", "ba", "day",
        "may", "them", "so", "no"
    };

    // vi | en for the language the question (or a reply) is written in; null when it cannot be told.
    public static string? DetectWritten(string text)
    {
        var (vi, en) = Scores(text);
        return vi == en ? null : vi > en ? "vi" : "en";
    }

    // True when a reply that should be in `expected` is clearly written in the other language.
    public static bool WrittenInOther(string reply, string expected)
    {
        var (vi, en) = Scores(reply);
        return expected == "en" ? vi >= 3 && vi > 2 * en : en >= 3 && en > 2 * vi;
    }

    private static (int Vi, int En) Scores(string text)
    {
        var vi = 0;
        var en = 0;
        var shared = 0;
        // Quoted text (titles, labels) is not the writer's own language.
        text = Quoted().Replace(text.Normalize(System.Text.NormalizationForm.FormC), " ");
        foreach (Match word in Word().Matches(text))
        {
            // A capitalized word inside a sentence is a name or a screen label ("Da Nang", "Current booking").
            if (char.IsUpper(word.Value[0]) && !SentenceStart(text, word.Index)) continue;
            if (HasVietnameseMarks(word.Value)) { vi++; continue; }
            var value = word.Value;
            if (Shared.Contains(value)) { shared++; continue; }
            if (EnglishFunction.Contains(value)) en++;
            else if (VietnameseUnmarked.Contains(value)) vi++;
        }
        return vi > en ? (vi + shared, en) : en > vi ? (vi, en + shared) : (vi, en);
    }

    private static bool SentenceStart(string text, int index)
    {
        for (var i = index - 1; i >= 0; i--)
        {
            if (char.IsWhiteSpace(text[i])) continue;
            return text[i] is '.' or '?' or '!' or ':' or '\n' or '-' or '(';
        }
        return true;
    }

    [GeneratedRegex("\"[^\"]*\"|“[^”]*”|«[^»]*»")]
    private static partial Regex Quoted();

    // Only standalone language instructions at the edges are removed. The question remains
    // subject to the same personal-data, intent and provider-egress checks as ordinary input.
    public static string? Requested(string message)
    {
        message = message.Normalize(System.Text.NormalizationForm.FormC);
        var match = PrefixInstruction().Match(message);
        if (!match.Success) match = SuffixInstruction().Match(message);
        return !match.Success ? null : PublicFaqRetrieval.Normalize(match.Groups["language"].Value)
            is "english" or "tieng anh" ? "en" : "vi";
    }

    public static string Question(string message)
    {
        message = message.Normalize(System.Text.NormalizationForm.FormC);
        var prefix = PrefixInstruction().Match(message);
        if (prefix.Success) return message[prefix.Length..].Trim();
        var suffix = SuffixInstruction().Match(message);
        return suffix.Success ? message[..suffix.Index].Trim() : message;
    }

    private const string Instruction = @"(?:(?:please|hãy|hay|vui lòng|vui long)\s+)?(?:(?:answer|respond|reply)(?:\s+me)?\s+in|(?:trả lời|tra loi)(?:\s+(?:bằng|bang))?)\s+(?<language>english|vietnamese|tiếng anh|tieng anh|tiếng việt|tieng viet)(?:\s*,?\s*(?:please|nhé|nhe))?";

    [GeneratedRegex(@"\A\s*" + Instruction + @"(?:\s*[:;,.]\s*|\s+|\z)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PrefixInstruction();

    [GeneratedRegex(@"(?:[?!.;,]\s*|\s+(?:and|và|va)\s+)" + Instruction + @"\s*[.!?]?\s*\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SuffixInstruction();

    internal static bool HasVietnameseMarks(string message) =>
        VietnameseMark().IsMatch(message.Normalize(System.Text.NormalizationForm.FormC));

    [GeneratedRegex("[đăâêôơưáàảãạấầẩẫậắằẳẵặéèẻẽẹếềểễệíìỉĩịóòỏõọốồổỗộớờởỡợúùủũụứừửữựýỳỷỹỵ]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex VietnameseMark();

    [GeneratedRegex(@"\p{L}[\p{L}\p{M}]*")]
    private static partial Regex Word();
}
