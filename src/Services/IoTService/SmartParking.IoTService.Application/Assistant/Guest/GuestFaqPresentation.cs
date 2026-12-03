using System.Text.RegularExpressions;

namespace SmartParking.IoTService.Application.Assistant.Guest;

internal sealed partial record GuestFaqPresentation(string Intent, string Question, int Points, bool BookingExample)
{
    private const string VietnamesePresentation =
        @"(?:(?:hãy|hay|vui\s+lòng|vui\s+long)\s+)?" +
        @"(?:trình\s+bày|trinh\s+bay|tóm\s+tắt|tom\s+tat|trả\s+lời|tra\s+loi|nêu|neu|viết|viet)" +
        @"(?:\s+(?:ngắn\s+gọn|ngan\s+gon))?" +
        @"(?:\s+(?:thành|thanh|bằng|bang|trong))?(?:\s*:\s*|\s+)" +
        @"(?<count>[1-5]|một|mot|hai|ba|bốn|bon|năm|nam)\s+(?:ý|y|gạch\s+đầu\s+dòng|gach\s+dau\s+dong)" +
        @"(?:\s+(?:ngắn(?:\s+gọn)?|ngan(?:\s+gon)?|chính|chinh))?(?:,?\s+(?:nhé|nhe|ạ))?";

    private const string EnglishPresentation =
        @"(?:please\s+)?(?:(?:summari[sz]e|present|answer|reply)(?:\s+(?:it|this))?\s+in|give\s+me|in)\s+" +
        @"(?<count>[1-5]|one|two|three|four|five)\s+(?:(?:short|brief|concise)\s+)?(?:bullets?|(?:bullet\s+)?points?)(?:,?\s+please)?";

    internal static GuestFaqPresentation? Resolve(string message, IReadOnlyList<PublicArticle> articles)
    {
        var question = AnswerLanguage.Question(message);
        var suffix = PresentationClause().Match(question);
        if (!suffix.Success) return null;

        var stem = question[..suffix.Index].Trim();
        var prefix = ExplanationPrefix().Match(stem);
        var subject = stem[prefix.Length..];
        var intent = GuestIntents.RestrictedIntent(stem) is null
            ? GuestIntents.Resolve(subject, articles)
            // Only the existing whole-question public policy grammar may admit a numeric stem.
            : PublicFaqIntents.MatchPublicPolicy(stem,
                PublicWorkflowQuestions.NormalizeWording(stem), articles)?.Id;
        if (intent is null) return null;

        var articleId = GuestIntents.ArticleId(intent);
        if (!articles.Any(article => article.Id == articleId)) return null;

        var points = PublicFaqRetrieval.Normalize(suffix.Groups["count"].Value) switch
        {
            "1" or "mot" or "one" => 1,
            "2" or "hai" or "two" => 2,
            "3" or "ba" or "three" => 3,
            "4" or "bon" or "four" => 4,
            "5" or "nam" or "five" => 5,
            _ => throw new InvalidOperationException("Unexpected FAQ presentation count.")
        };
        var bookingExample = articleId == "booking-guide" && points == 3 &&
            BookingPreparationExample().IsMatch(PublicFaqRetrieval.Normalize(subject));
        return new(intent, subject, points, bookingExample);
    }

    internal string ProviderInstruction(bool english)
    {
        if (BookingExample)
            return english
                ? "Give exactly three short numbered points on separate lines, starting with '1. Vehicle type:', '2. Booking time:', and '3. Facility:'. Explain why each check matters. Include a clearly labeled hypothetical example ('For example, if ...'), without claiming any actual availability, price or transaction."
                : "Trả lời đúng 3 ý ngắn, mỗi ý một dòng, lần lượt bắt đầu bằng '1. Loại xe:', '2. Thời gian:', '3. Bãi đỗ:'. Giải thích vì sao cần từng bước kiểm tra. Lồng một ví dụ giả định có cụm 'Ví dụ, nếu' và không khẳng định chỗ trống, giá hoặc giao dịch thực tế.";

        return english ? $"Answer in {Points} short numbered points when supported by the source."
            : $"Trình bày trong {Points} ý ngắn có đánh số nếu nguồn đủ thông tin.";
    }

    internal static string? FormatPublished(GuestFaqPresentation? presentation, PublicArticle article, string fallback, bool english)
    {
        if (presentation is null) return null;

        const string languageNotice = "The answer is currently available in Vietnamese only.";
        var actualEnglish = english && article.SourceLocale != "vi";
        var paragraphs = (actualEnglish ? article.En : article.Vi)
            .Split("\n\n", StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        string[] items = presentation.Intent switch
        {
            "booking-start" => PublishedSteps().Matches(fallback).Select(step => step.Groups["step"].Value).ToArray(),
            "booking-advance" or "booking-minimum-duration" or "booking-maximum-duration" =>
                Sentences(paragraphs, actualEnglish ? "Published defaults include" : "Các mặc định được công bố"),
            "payment-guide" when !actualEnglish && PublicFaqRetrieval.Normalize(presentation.Question) is
                "how to pay" or "huong dan thanh toan" or "thanh toan the nao" or "cach thanh toan" =>
                [.. Sentences(paragraphs, "Xem số tiền và điều khoản"), .. Sentences(paragraphs, "Ảnh chụp chuyển khoản")],
            _ => []
        };
        if (items.Length < presentation.Points) return null;

        var bullets = Enumerable.Range(0, presentation.Points).Select(index =>
        {
            var start = index * items.Length / presentation.Points;
            var end = (index + 1) * items.Length / presentation.Points;
            return $"{index + 1}. {string.Join(' ', items[start..end])}";
        });
        var content = string.Join('\n', bullets);
        return english && !actualEnglish ? languageNotice + "\n\n" + content : content;
    }

    private static string[] Sentences(string[] paragraphs, string prefix)
    {
        var paragraph = paragraphs.FirstOrDefault(text => text.StartsWith(prefix, StringComparison.Ordinal));
        return paragraph is null ? [] : SentenceBoundary().Split(paragraph);
    }

    [GeneratedRegex(@"^[1-9]\. (?<step>[^\n]+)", RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex PublishedSteps();

    [GeneratedRegex(@"(?<=\.) +(?=\p{Lu})", RegexOptions.CultureInvariant)]
    private static partial Regex SentenceBoundary();

    [GeneratedRegex(@"(?:[,.!?;:]\s*|\s+)(?:" + VietnamesePresentation + "|" + EnglishPresentation + @")\s*[.!?]?\s*\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex PresentationClause();

    [GeneratedRegex(@"\A(?:(?:hãy|hay)\s+)?(?:giải\s+thích|giai\s+thich)\s+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ExplanationPrefix();

    [GeneratedRegex(@"\Abang (?:mot )?vi du gia dinh vi sao (?:tai xe|nguoi lai) nen kiem tra loai xe thoi gian va thong tin bai truoc khi dat cho(?: tren smartpark)?\z",
        RegexOptions.CultureInvariant)]
    private static partial Regex BookingPreparationExample();
}
