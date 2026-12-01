using System.Text.RegularExpressions;
using SmartParking.IoTService.Application.Assistant.Chat;
using SmartParking.IoTService.Application.Assistant.Guest;

namespace SmartParking.IoTService.Application.Assistant.Knowledge;

// Provider-only gate: private identifiers remain usable by authorized deterministic readers.
public static class ProviderPrivacy
{
    // Amounts with a money/time/distance unit are not coordinates: grouped thousands ("20.000đ")
    // or at most two decimals ("1,5 giờ"). Four-decimal values keep the coordinate check even with a unit.
    private const string Quantity =
        @"(?<![\w.])[+-]?(?:\d{1,3}(?:\.\d{3})+|\d+(?:[.,]\d{1,2})?)\s*(?:(?:dong|vnd|nghin|ngan|phut|gio|km|d|k)(?!\w)|₫|%)";

    // Read/search intent is routed locally; it is not itself sensitive content.
    // Keep this final question gate for direct adapters as well as the normal dispatcher.
    public static bool CanSendQuestion(string text) => !Unsafe(text) && !ParkingSearchParser.HasPlaceSearchIntent(text) && !ReadTools.CanRead(ReadTools.Normalize(text));

    public static bool Unsafe(string text)
    {
        var normalized = ReadTools.Normalize(text);
        var located = Regex.Replace(normalized, Quantity, " ");
        return KnowledgeChatGuard.ContainsSensitive(text) ||
            Regex.IsMatch(normalized, @"\b[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}\b|\b[0-9a-f]{32}\b") ||
            Regex.IsMatch(normalized, @"\b\d[\s.-]*\d[\s.-]*(?:[a-z][\s.-]*){1,2}(?:\d[\s.-]*)?\d(?:[\s.-]*\d){3,4}\b") ||
            Regex.IsMatch(located, @"(?<![\w.])[+-]?\d{1,3}(?:\.\d+)?\s*[,;]\s*[+-]?\d{1,3}(?:\.\d+)?(?![\w.])") ||
            // Conservative: a decimal can be an exact location even without a coordinate label.
            Regex.IsMatch(located, @"(?<![\w.])[+-]?\d{1,3}\.\d{2,}(?!\w|\.\d)") ||
            Regex.IsMatch(normalized, @"\b(?:lat(?:itude)?|lon(?:gitude)?|gps|toa do)\s*[:=]?\s*[+-]?\d") ||
            Regex.IsMatch(normalized, @"\b(?:client[ _-]?secret|secret|private[ _-]?key|connection[ _-]?string|authorization)\s*(?::|=|\bla\b|\bis\b)\s*[^\s]+|-----begin (?:rsa |ec |encrypted )?private key-----") ||
            Regex.IsMatch(normalized, @"\b(?:order|session|booking|reservation)(?:id| id| code)\s+(?:is\s+)?[a-z0-9_-]{3,}\b") ||
            Regex.IsMatch(normalized, @"\b(?:order|session|booking|reservation)(?:id| id| code)?\s+(?:[a-z0-9]+[-_])+[a-z0-9]+\b") ||
            Regex.IsMatch(normalized, @"\b(?:order|session|booking|reservation)(?:id| id| code)?\s*[:=#]\s*[a-z0-9][a-z0-9_-]{2,}|\b(?:ma don|ma phien|ma lich dat)\s*(?:[:=#]\s*)?[a-z0-9_-]{3,}") ||
            Regex.IsMatch(normalized, @"\b(?:order|session|booking|reservation|ma don|ma phien|ma lich dat)(?:id| id| code)?\s*[:=#]?\s*(?=[a-z0-9_-]*\d)[a-z0-9_-]{4,}") ||
            Regex.IsMatch(normalized, @"\b[\w.+-]+@[\w.-]+\.[a-z]{2,}\b");
    }
}
