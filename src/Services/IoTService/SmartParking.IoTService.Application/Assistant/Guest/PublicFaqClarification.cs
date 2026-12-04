namespace SmartParking.IoTService.Application.Assistant.Guest;

internal static class PublicFaqClarification
{
    // An unresolved topic can support a follow-up question even when it cannot support an answer.
    // Both alternatives must be identifiable sections of the current publication.
    internal static string? Ask(string message, IReadOnlyList<PublicArticle> articles, bool english)
    {
        var question = AnswerLanguage.Question(message);
        if (question.Length > 320 || GuestIntents.RestrictedIntent(question) is not null) return null;
        var normalized = " " + PublicFaqRetrieval.Normalize(question) + " ";
        var matches = articles.Select(article =>
        {
            var aliases = article.SearchTerms ?? [];
            var strength = aliases.Select(alias => PublicFaqRetrieval.Normalize(alias))
                .Where(alias => alias.Contains(' ') && normalized.Contains(" " + alias + " ", StringComparison.Ordinal))
                .Select(alias => alias.Length).DefaultIfEmpty().Max();
            return (Article: article, Strength: strength);
        }).Where(item => item.Strength > 0).OrderByDescending(item => item.Strength).Take(2).ToArray();
        if (matches.Length == 0 || matches.Length == 2 && matches[0].Strength == matches[1].Strength) return null;
        var article = matches[0].Article;
        if (english && article.SourceLocale == "vi") return null;
        var terms = PublicFaqRetrieval.Terms(normalized).ToHashSet(StringComparer.Ordinal);
        var headings = (english ? article.En : article.Vi).Split('\n')
            .Where(line => line.StartsWith("#### [", StringComparison.Ordinal) && line.Contains("] ", StringComparison.Ordinal))
            .Select(line => line[(line.IndexOf("] ", StringComparison.Ordinal) + 2)..].Trim())
            .Where(title => title.Length is > 0 and <= 100).Distinct(StringComparer.Ordinal)
            .Select(title => (Title: title, Score: PublicFaqRetrieval.Terms(PublicFaqRetrieval.Normalize(title)).Count(terms.Contains)))
            .Where(item => item.Score > 0).OrderByDescending(item => item.Score).Take(2)
            .Select(item => item.Title).ToArray();
        return headings.Length == 2 ? english
            ? $"Which part would you like help with: “{headings[0]}”, “{headings[1]}”, or another issue?"
            : $"Bạn muốn hỏi về “{headings[0]}”, “{headings[1]}”, hay một vấn đề khác?" : null;
    }
}
