using System.Text.RegularExpressions;
using SmartParking.IoTService.Application.Assistant.Chat;

namespace SmartParking.IoTService.Application.Assistant.Navigation;

// Catches replies that send a non-Driver user to the Driver Help/Support menu without the exact
// "Help → Support" label (for example "the Help screen in the Driver account menu"). A Driver account
// route without that menu, such as Booking → Payment history for personal parking, is not matched.
internal static class DriverMenuRedirect
{
    // Not the Driver menu: the Operator ticket screen and the public Support page of the home page.
    private static readonly string[] NotDriverMenu =
    [
        "driver support tickets", "trang support cong khai", "public support page", "support page on the home page"
    ];

    private static readonly Regex Sentence = new(@"[.!?;:\n]+", RegexOptions.CultureInvariant);
    private static readonly Regex DriverWord = new(@"\b(?:driver|drivers|tai xe|nguoi lai(?: xe)?)\b", RegexOptions.CultureInvariant);
    // Help/Support used as a menu: next to a menu noun, written as a path, or as the object of "open/use".
    private static readonly Regex MenuReference = new(
        @"\b(?:menu|muc|man hinh|trang|tab|section|screen|page|area)\s+(?:help|support|ho tro|tro giup)\b|" +
        @"\b(?:help|support|ho tro|tro giup)\s+(?:menu|section|screen|tab|page|area)\b|" +
        @"\bhelp\s*(?:→|->|>|/)\s*support\b|" +
        @"\b(?:use|open|go to|via|through|vao|mo|dung|chon|qua)\s+(?:its\s+|the\s+|their\s+)?(?:help|support|tro giup)\b|" +
        // A bare list item ("- Help") under a Driver account line.
        @"^\s*[-*•\d)]*\s*(?:help|support|ho tro|tro giup)\s*$",
        RegexOptions.CultureInvariant);
    // A boundary statement ("operators do not use the Driver Help menu") is not a redirect. "dung" is
    // left out: without diacritics it is both "use" and "do not".
    private static readonly Regex Negation = new(
        @"\b(?:khong|chua|not|never|don't|doesn't|do not|does not|cannot|can't)\b", RegexOptions.CultureInvariant);
    private static readonly Regex SignIn = new(
        @"\b(?:dang nhap|sign(?:ed|s)?[ -]in|log(?:ged|s)?[ -]?in)\b", RegexOptions.CultureInvariant);
    private static readonly Regex OwnTicket = new(@"\b(?:ve|tickets?)\b", RegexOptions.CultureInvariant);

    internal static bool Matches(string role, string reply)
    {
        if (role == "driver") return false;
        var normalized = ReadTools.Normalize(reply);
        foreach (var phrase in NotDriverMenu) normalized = normalized.Replace(phrase, " ", StringComparison.Ordinal);
        var sentences = Sentence.Split(normalized);
        for (var index = 0; index < sentences.Length; index++)
        {
            var sentence = sentences[index];
            var menu = MenuReference.Match(sentence);
            if (!menu.Success) continue;
            // "Use the Driver account. Then open Help." splits the context over two sentences; a list over three.
            var first = Math.Max(0, index - 2);
            if (!sentences[first..(index + 1)].Any(context => DriverWord.IsMatch(context))) continue;
            // Negation counts only in the clause leading to the menu: "Nếu không được, hãy vào menu Help" is a redirect.
            var lead = sentence[..menu.Index];
            if (Negation.IsMatch(lead[(lead.LastIndexOf(',') + 1)..])) continue;
            // A guest may be told that their own Driver tickets live in that menu after signing in.
            if (role == "guest" && SignIn.IsMatch(sentence) && OwnTicket.IsMatch(sentence)) continue;
            return true;
        }
        return false;
    }
}
