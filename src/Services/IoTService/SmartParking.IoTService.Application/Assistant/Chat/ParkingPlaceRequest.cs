using System.Text.RegularExpressions;

namespace SmartParking.IoTService.Application.Assistant.Chat;

// Only a browser may resolve a place. This contains no guessed coordinates.
public sealed record ParkingPlaceRequest(string Query, string SearchMessage)
{
    public bool Valid => Query.Length is > 0 and <= 100;

    public static ParkingPlaceRequest? Parse(string message)
    {
        if (!ParkingSearchParser.IsRequest(message)) return null;
        var match = Regex.Match(message, ParkingSearchParser.PlaceMarker + @"(?<place>.+)", RegexOptions.IgnoreCase);
        if (!match.Success) return null;
        var candidate = match.Groups["place"].Value;
        var suffix = Regex.Match(candidate, @"(?:[,;]\s*|\s+)(?=(?:chiều|chieu|sáng|sang|hiện tại|hien tai|không ngay|khong ngay|not now|dưới|duoi|under|tối đa|toi da|không quá|khong qua|at most|từ\s+\d|tu\s+\d|from\b|hôm nay|hom nay|ngày mai|ngay mai|mai\b|today\b|tomorrow\b|bán kính|ban kinh|within\b|trong\s+\d|gần nhất|gan nhat|nearest\b|closest\b|rẻ nhất|re nhat|cheapest\b|còn chỗ|con cho|available only|only available|most available|(?:sort|radius|available|from|to|min|max|lot)=))", RegexOptions.IgnoreCase);
        var place = (suffix.Success ? candidate[..suffix.Index] : candidate).Trim(' ', ',', ';', '?', '!', '.', '"', '\'');
        var folded = ReadTools.Normalize(place);
        if (place.Length == 0 || folded is "toi" or "minh" or "day" or "toi day" or "me" or "here" or "me now" or "nhat") return null;
        var resume = message[..match.Index].TrimEnd() + (suffix.Success ? " " + candidate[suffix.Index..].TrimStart(' ', ',', ';') : "");
        if (ReadTools.Normalize(resume) == "parking") resume = "find parking";
        return new(place, resume.Trim());
    }

    public override string ToString() => "[PLACE REQUEST REDACTED]";
}
