using System.Globalization;
using System.Text.RegularExpressions;

namespace SmartParking.IoTService.Application.Assistant.Chat;

public static class ParkingSearchParser
{
    internal const string PlaceMarker = @"\b(?:gần|gan|quanh|ở|o(?!\s+(?:to|do)\b)|near|around|at)\s+";
    private const string Vehicle = @"\b(?:car|motorcycle|o to|xe hoi|xe may)\b";
    private const string Amount = @"(\d{1,3}(?:\.\d{3})+|[+-]?\d+)\s*(k|nghin|ngan|vnd|dong|d|₫)(?!\w)";

    // Conservative provider-boundary detection, independent of FAQ/unsupported-filter exclusions.
    public static bool HasPlaceSearchIntent(string text)
    {
        var normalized = ReadTools.Normalize(text);
        return Regex.IsMatch(normalized, @"^(?:(?:please |help me )?(?:find|search) (?:car |motorcycle )?parking\b|(?:cheapest|nearest|most available) (?:car |motorcycle )?parking\b|(?:giup toi |toi muon )?tim bai\b|parking\b|(?:chi )?bai\b)") &&
            Regex.IsMatch(text, PlaceMarker, RegexOptions.IgnoreCase);
    }

    // "How do I search?" is FAQ guidance, not a live search request.
    public static bool IsRequest(string text)
    {
        var normalized = ReadTools.Normalize(text);
        // Explicit names are literal filters, even when a name contains a policy word such as Huy.
        if (Regex.IsMatch(normalized, @"^(?:(?:giup toi |toi muon )?tim bai ten|(?:please )?(?:find|search) (?:car |motorcycle )?parking named)\s+")) return true;
        const string faq = @"\b(?:bien so|dang truc|duoc giao|de nghi|hieu luc|chinh sach|polic\w*|nhu the nao|the nao|lam sao|lam the nao|cach nao|thi sao|xu ly sao|co duoc khong|la gi|tai sao|huong dan|goi (?:thang|nam)|monthly|yearly|annual|hoan tien|huy|dong cua|refund\w*|cancel\w*|clos(?:ed|ure)|what happens|how (?:do|can|to|does))\b";
        const string prefix = @"^(?:(?:please |help me )?(?:find|search) (?:car |motorcycle )?parking\b|(?:cheapest|nearest|most available) (?:car |motorcycle )?parking\b|(?:giup toi |toi muon )?tim bai|parking (?:nearby|near|around|at)\b|(?:chi )?bai\b|(?:hom nay|mai|ngay mai|ngay kia)\b.*\bcon cho\b)";
        var location = Regex.Match(text, PlaceMarker, RegexOptions.IgnoreCase);
        // Policy words can be part of a place name. Never send those live-search turns to FAQ.
        if (location.Success && Regex.IsMatch(normalized, prefix) &&
            !Regex.IsMatch(ReadTools.Normalize(text[..location.Index]), faq) &&
            !Regex.IsMatch(ReadTools.Normalize(text[(location.Index + location.Length)..]), @"^(?:toi|minh|day|me|here)(?: now)?$")) return true;
        return !Regex.IsMatch(normalized, faq) && Regex.IsMatch(normalized, prefix);
    }

    internal static bool IsVietnameseRequest(string text) => IsRequest(text) &&
        !Regex.IsMatch(text, @"^(?:(?:please |help me )?(?:find|search) (?:car |motorcycle )?parking|(?:cheapest|nearest|most available) (?:car |motorcycle )?parking|parking (?:nearby|near|around|at))\b");

    public static ParkingSearchIntent Parse(string message, SearchOrigin? origin, DateTimeOffset now)
    {
        var text = ReadTools.Normalize(message);
        var problems = new List<string>();
        if (origin is not { Valid: true }) problems.Add("origin");
        var keyword = Keyword(message);
        if (keyword is not null)
        {
            // Remove only the site-name span before parsing semantic filters. A site called Mai or Car
            // is not a date/category, and an explicit category after the name must remain intact.
            var marker = Regex.Match(text, @"\bbai ten\s+|\b(?:parking|site) named\s+");
            var nameFrom = marker.Success ? marker.Index + marker.Length : Math.Max(0, text.IndexOf("bai ", StringComparison.Ordinal) + 4);
            var nameAt = text.IndexOf(ReadTools.Normalize(keyword), nameFrom, StringComparison.Ordinal);
            if (nameAt >= 0) text = text.Remove(nameAt, ReadTools.Normalize(keyword).Length);
        }
        // A place label is never evidence of a requested vehicle category.
        var vehicleText = Regex.Split(text, @"\b(?:gan|near)\b")[0];
        var types = Regex.Matches(vehicleText, Vehicle).Select(m => m.Value is "car" or "o to" or "xe hoi" ? "CAR" : "MOTORCYCLE").Distinct().ToArray();
        if (types.Length != 1) problems.Add("vehicle");
        var options = new Dictionary<string, string>();
        foreach (Match match in Regex.Matches(text, @"\b([a-z]+)=(\S+)"))
        {
            if (!options.TryAdd(match.Groups[1].Value, match.Groups[2].Value) ||
                match.Groups[1].Value is not ("radius" or "available" or "lot" or "from" or "to" or "min" or "max" or "sort")) problems.Add("filters");
        }
        decimal radius = 5;
        var radiusMatch = Regex.Match(text, @"\b(?:ban kinh|within|trong)\s+([+-]?\d+(?:[.,]\d+)?)\s*km\b");
        if (Regex.IsMatch(text, @"\bban kinh\b") && !radiusMatch.Success && !options.ContainsKey("radius")) problems.Add("filters");
        if (options.TryGetValue("radius", out var r) || radiusMatch.Success)
        {
            r ??= radiusMatch.Groups[1].Value.Replace(',', '.');
            if (!decimal.TryParse(r, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out radius) || radius is <= 0 or > 50) problems.Add("filters");
        }
        var available = Regex.IsMatch(text, @"\b(?:con cho|available only|only available)\b");
        if (options.TryGetValue("available", out var a) && !bool.TryParse(a, out available)) problems.Add("filters");
        string? lot = null;
        if (options.TryGetValue("lot", out lot) && lot is not ("outdoor" or "basement" or "multi_storey")) problems.Add("filters");
        var sorts = new List<string>();
        if (Regex.IsMatch(text, @"\b(?:re nhat|cheapest|lowest price)\b")) sorts.Add("price");
        if (Regex.IsMatch(text, @"\b(?:nhieu cho nhat|con nhieu cho|most available|most spaces)\b")) sorts.Add("availability");
        if (Regex.IsMatch(text, @"\b(?:gan nhat|nearest|closest)\b")) sorts.Add("distance");
        if (options.TryGetValue("sort", out var sort)) sorts.Add(sort);
        if (sorts.Distinct().Count() > 1 || sorts.Any(s => s is not ("distance" or "price" or "availability"))) problems.Add("filters");
        var time = ParkingSearchTimeParser.Parse(text, options, now);
        if (time.Problem is not null) problems.Add(time.Problem);
        long? min = Price(text, options, "min", @"(?:tong (?:gia|tien) )?(?:tu|toi thieu|at least)\s+" + Amount, problems);
        long? max = Price(text, options, "max", @"(?:tong (?:gia|tien) )?(?:den|duoi|toi da|khong qua|at most|under)\s+" + Amount, problems);
        if ((min.HasValue || max.HasValue) && !time.Start.HasValue || min > max) problems.Add("filters");
        if (keyword?.Length > 100) problems.Add("filters");
        return problems.Count > 0 ? new(null, problems.Distinct().ToArray()) : new(new(
            origin!.Latitude!.Value, origin.Longitude!.Value, types[0], radius, available, lot,
            time.Start, time.End, min, max, keyword, sorts.FirstOrDefault()), []);
    }

    private static string? Keyword(string message)
    {
        var match = Regex.Match(message.Trim(), @"(?:\bbãi|\bbai)\s+(?:tên|ten)\s+(.+)|(?:\bparking named|\bsite named)\s+(.+)", RegexOptions.IgnoreCase);
        var explicitName = match.Success;
        if (!explicitName) match = Regex.Match(message.Trim(), @"(?:\bbãi|\bbai)\s+(.+)", RegexOptions.IgnoreCase);
        if (!match.Success) return null;
        var name = (match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value).Trim(' ', '"', '\'', '?', '.', '!');
        var folded = ReadTools.Normalize(name);
        if (!explicitName && Regex.IsMatch(folded, @"^(?:khong\b|not\b|do |dau |xe |o to\b|car\b|motorcycle\b|gan\b|near\b|re nhat\b|con\b|nhieu\b|hom nay\b|mai\b|tu \d|ngay\b|now\b|radius=)")) return null;
        if (explicitName)
        {
            // Internal words such as Car or Mai belong to a literal name, not vehicle/date evidence.
            // Preserve the existing vehicle/date/time suffix, e.g. "Minh Huy ô tô mai từ 8h".
            name = Regex.Split(name, @"\s+(?=(?:(?:ô tô|o to|xe hơi|xe hoi|xe máy|xe may|car|motorcycle)\s+)?(?:hôm nay|hom nay|ngày mai|ngay mai|mai|today|tomorrow)\s+(?:từ\b|tu\b|from\b|lúc\b|luc\b|at\b|\d))", RegexOptions.IgnoreCase)[0];
            name = Regex.Split(name, @"\s+(?:cho\b|for\b|cheapest\b|lowest price\b|nearest\b|closest\b|most spaces\b|most available\b|available only\b|only available\b|from\b|gần\b|gan\b|near\b|trong\b|within\b|bán kính\b|ban kinh\b|rẻ nhất\b|re nhat\b|nhiều chỗ\b|nhieu cho\b|còn chỗ\b|con cho\b|từ\s+\d|tu\s+\d|(?:sort|radius|available|from|to|min|max|lot)=)", RegexOptions.IgnoreCase)[0].Trim(' ', '"', '\'', '?', '.', '!');
            name = Regex.Replace(name, @"\s+(?:hôm nay|hom nay|ngày mai|ngay mai|mai|today|tomorrow)$", "", RegexOptions.IgnoreCase).Trim();
            // Preserve the existing unquoted "site name car" shorthand at the end of a name.
            name = Regex.Replace(name, @"\s+(?:ô tô|o to|xe hơi|xe hoi|xe máy|xe may|car|motorcycle)$", "", RegexOptions.IgnoreCase).Trim();
            return name.Length > 0 ? name : null;
        }
        name = Regex.Split(name, @"\s+(?:cho\b|for\b|cheapest\b|lowest price\b|nearest\b|closest\b|most spaces\b|most available\b|available only\b|only available\b|today\b|tomorrow\b|from\b|ô tô\b|o to\b|xe hơi\b|xe hoi\b|xe máy\b|xe may\b|car\b|motorcycle\b|gần\b|gan\b|near\b|trong\b|within\b|bán kính\b|ban kinh\b|rẻ nhất\b|re nhat\b|nhiều chỗ\b|nhieu cho\b|còn chỗ\b|con cho\b|từ\b|tu\b|hôm nay\b|hom nay\b|mai\b|ngày\b|ngay\b|(?:sort|radius|available|from|to|min|max|lot)=)", RegexOptions.IgnoreCase)[0].Trim(' ', '"', '\'', '?', '.', '!');
        return name.Length > 0 ? name : null;
    }

    private static long? Price(string text, IReadOnlyDictionary<string, string> options, string key, string pattern, List<string> problems)
    {
        var match = Regex.Match(text, pattern);
        if (!options.TryGetValue(key, out var value) && !match.Success) return null;
        // Dots in a matched amount are Vietnamese thousand separators ("50.000đ").
        value ??= match.Groups[1].Value.Replace(".", "", StringComparison.Ordinal);
        if (!long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var amount) || amount < 0) { problems.Add("filters"); return null; }
        try { return checked(amount * (match.Success && !options.ContainsKey(key) && match.Groups[2].Value is "k" or "nghin" or "ngan" ? 1000 : 1)); }
        catch (OverflowException) { problems.Add("filters"); return null; }
    }
}
