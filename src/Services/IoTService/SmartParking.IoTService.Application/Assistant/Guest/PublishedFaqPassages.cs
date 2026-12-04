using System.Text.RegularExpressions;

namespace SmartParking.IoTService.Application.Assistant.Guest;

internal static partial class PublishedFaqPassages
{
    internal static string? Select(string intent, PublicArticle article, bool english, bool includeMarked = true,
        string? question = null)
    {
        var englishSource = english && article.SourceLocale != "vi";
        var body = englishSource ? article.En : article.Vi;
        var marked = includeMarked ? MarkedSection(body, intent) : null;
        if (marked is not null)
        {
            if (intent == "booking-refund" && question is not null)
                marked = SelectRefundBand(marked, question, englishSource) ?? marked;
            return WithLanguageNotice(marked, english, englishSource);
        }

        var prefixes = (intent, englishSource) switch
        {
            ("booking-facility-refund", false) => new[] { "Trường hợp bãi không thể cung cấp dịch vụ" },
            ("booking-facility-refund", true) => new[] { "If the facility cannot provide the service" },
            ("booking-vehicle-change", false) => new[] { "Một bãi có thể phục vụ" },
            ("booking-vehicle-change", true) => new[] { "A facility can serve" },
            ("booking-advance", false) => new[] { "Các mặc định được công bố" },
            ("booking-advance", true) => new[] { "Published defaults include" },
            ("booking-refund", false) => new[] { "Bạn thực hiện yêu cầu hủy hoặc hoàn tiền", "Mức mặc định cho tự nguyện hủy",
                "Cơ sở tính là số tiền đủ điều kiện", "Hủy booking, chấp thuận hoàn và thực trả tiền hoàn" },
            ("refund-status-guidance", false) => new[] { "Hủy booking, chấp thuận hoàn và thực trả tiền hoàn" },
            ("parking-overnight-threshold", false) => new[] { "Ngưỡng miễn phí thông thường", "Biểu giá có thể chia" },
            ("parking-overstay", false) => new[] { "Nếu đỗ quá giờ kết thúc đã đặt" },
            ("parking-alternative-space", false) => new[] { "Đặt theo ô cụ thể", "Nếu có đề nghị chỗ thay thế" },
            ("reservation-load-guidance", false) => new[] { "Không có kết quả và không tải được dữ liệu" },
            ("parking-entry-help", false) => new[] { "Khi tới cổng, hãy theo hướng dẫn" },
            _ => []
        };
        if (prefixes.Length == 0) return null;
        var paragraphs = body.Split("\n\n", StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var selected = new List<string>(prefixes.Length);
        foreach (var prefix in prefixes)
        {
            var matches = paragraphs.Where(paragraph => paragraph.StartsWith(prefix, StringComparison.Ordinal)).Take(2).ToArray();
            if (matches.Length != 1) return null;
            selected.Add(matches[0]);
        }

        return WithLanguageNotice(string.Join("\n\n", selected), english, englishSource);
    }

    // Only specialize an exact, single duration. Every threshold, rate and qualification
    // comes from the active publication. Older prose-only publications use the full passage.
    private static string? SelectRefundBand(string passage, string question, bool english)
    {
        var normalized = PublicFaqRetrieval.Normalize(question);
        var seconds = PublicFaqIntents.ExactCancellationSeconds(question, normalized);
        if (seconds is null) return null;
        if (ReadRefundBands(passage) is not { } bands) return null;
        var minutes = seconds.Value / 60;
        var remainder = seconds.Value % 60;
        var rate = bands.RateFor(minutes);
        var durationText = english ? $"{minutes} minutes" : $"{minutes} phút";
        if (remainder != 0) durationText += english ? $" {remainder} seconds" : $" {remainder} giây";
        var answer = english
            ? $"For voluntary cancellation {durationText} before the booking starts, the default refund rate is {rate}%."
            : $"Nếu khách tự hủy lượt đặt trước giờ bắt đầu {durationText}, mức hoàn mặc định là {rate}%.";
        var paragraphs = passage.Split("\n\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var basis = paragraphs.LastOrDefault(p => p.StartsWith(english ? "Refunds are based on" : "Mức hoàn tính trên",
            StringComparison.Ordinal));
        return basis is null ? null : answer + "\n\n" + basis;
    }

    // The voluntary-cancellation tiers of a published passage. The bullet form keeps its first-table reading;
    // with prose, the sentence form of publication 0.4.1 is read too and exactly one distinct table must be found.
    internal static RefundBandTable? ReadRefundBands(string passage, bool prose = false)
    {
        passage = passage.ReplaceLineEndings("\n");
        var tables = RefundBands().Matches(passage).Concat(prose ? ProseRefundBands().Matches(passage) : [])
            .Select(match => new RefundBandTable(int.Parse(match.Groups["full"].Value),
                int.Parse(match.Groups["partial"].Value), int.Parse(match.Groups["fullRate"].Value),
                int.Parse(match.Groups["partialRate"].Value), int.Parse(match.Groups["lateRate"].Value)))
            .Distinct().Take(2).ToArray();
        var table = prose ? tables.Length == 1 ? tables[0] : null : tables.FirstOrDefault();
        return table is not null && table.Partial < table.Full ? table : null;
    }

    [GeneratedRegex(@"(?m)^- t ≥ (?<full>[0-9]{1,6}) (?:phút|minutes) → (?<fullRate>[0-9]{1,3})%\n- (?<partial>[0-9]{1,6}) (?:phút|minutes) ≤ t < \k<full> (?:phút|minutes) → (?<partialRate>[0-9]{1,3})%\n- t < \k<partial> (?:phút|minutes) → (?<lateRate>[0-9]{1,3})%$")]
    private static partial Regex RefundBands();

    [GeneratedRegex(@"tự nguyện hủy reservation: trước giờ bắt đầu từ (?<full>[0-9]{1,6}) phút trở lên hoàn (?<fullRate>[0-9]{1,3})%; từ (?<partial>[0-9]{1,6}) phút đến dưới \k<full> phút hoàn (?<partialRate>[0-9]{1,3})%; dưới \k<partial> phút hoàn (?<lateRate>[0-9]{1,3})%[;.]")]
    private static partial Regex ProseRefundBands();

    private static string? MarkedSection(string body, string intent)
    {
        const string heading = "\n#### ";
        var text = "\n" + body;
        var parts = text.Split(heading, StringSplitOptions.None);
        var matches = parts.Skip(1).Where(part => part.StartsWith("[" + intent + "] ", StringComparison.Ordinal)).Take(2).ToArray();
        if (matches.Length != 1) return null;
        var newline = matches[0].IndexOf('\n');
        if (newline < 0) return null;
        var passage = matches[0][(newline + 1)..].Trim();
        return passage.Length == 0 ? null : passage;
    }

    private static string WithLanguageNotice(string content, bool english, bool englishSource) =>
        english && !englishSource ? "The answer is currently available in Vietnamese only.\n\n" + content : content;
}
