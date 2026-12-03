using System.Globalization;
using System.Text.RegularExpressions;

namespace SmartParking.IoTService.Application.Assistant.Chat;

internal static class ParkingSearchTimeParser
{
    private const string Hour = @"(?<![\d.])(?<hour>\d{1,2})(?:(?:h(?<minute>\d{2})?|:(?<minute>\d{2}))(?:\s*(?<meridiem>am|pm))?|\s*(?<meridiem>am|pm))(?![\w\d])";
    private static readonly TimeSpan Vietnam = TimeSpan.FromHours(7);

    internal static SearchTimeRange Parse(string text, IReadOnlyDictionary<string, string> options, DateTimeOffset now)
    {
        DateTimeOffset? start, end;
        if (options.ContainsKey("from") || options.ContainsKey("to"))
        {
            if (!options.TryGetValue("from", out var from) || !options.TryGetValue("to", out var to)) return new(null, null, "end");
            if (!Instant(from, out var s) || !Instant(to, out var e)) return new(null, null, "time");
            (start, end) = (s.ToOffset(Vietnam), e.ToOffset(Vietnam));
        }
        else
        {
            var hours = Regex.Matches(text, Hour);
            var unsupportedDate = Regex.IsMatch(text, @"\b(?:thu\s+(?:[a-z]+|[2-7])|chu nhat|tuan sau|next|monday|tuesday|wednesday|thursday|friday|saturday|sunday|tonight|later)\b|\b\d{1,2}/\d{1,2}\b");
            var unsupportedTime = Regex.IsMatch(Regex.Replace(text, @"\b(?:ngay bay gio|bay gio|right now|now)\b", ""),
                @"\b(?:gio|tieng|phut|hours?|minutes?|luc)\b|\bat\s+\d|\bin\s+(?:\d|one|two|three|four|five|six|seven|eight|nine|ten)\b");
            if (unsupportedTime) return new(null, null, hours.Count == 1 ? "end" : "time");
            var dated = unsupportedDate || Regex.IsMatch(text, @"\b(?:mai|hom nay|ngay kia|today|tomorrow|chieu|sang|dem|ngay \d|\d{4}-\d{2}-\d{2}|khong (?:ngay )?bay gio|not now)\b");
            if (unsupportedDate) return new(null, null, "time");
            if (hours.Count == 1) return new(null, null, "end");
            if (hours.Count == 0) return new(null, null, dated ? "time" : null);
            if (hours.Count != 2 || !Regex.IsMatch(text, @"(?:den|to|until|[–—-])\s*\d{1,2}(?:h|:|\s*(?:am|pm))")) return new(null, null, "time");
            var date = DateOnly.FromDateTime(now.ToOffset(Vietnam).DateTime);
            var explicitDates = Regex.Matches(text, @"\b\d{4}-\d{2}-\d{2}\b");
            var days = Regex.Matches(text, @"\b(?:ngay mai|mai|ngay kia|hom nay|today|tomorrow)\b");
            if (explicitDates.Count + days.Count != 1) return new(null, null, "time");
            if (explicitDates.Count == 1)
            {
                if (!DateOnly.TryParseExact(explicitDates[0].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date)) return new(null, null, "time");
            }
            else date = date.AddDays(days[0].Value is "ngay kia" ? 2 : days[0].Value is "mai" or "ngay mai" or "tomorrow" ? 1 : 0);
            if (!Minutes(hours[0], text, out var first) || !Minutes(hours[1], text, out var last)) return new(null, null, "time");
            start = new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue).AddMinutes(first), Vietnam);
            end = new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue).AddMinutes(last), Vietnam);
        }
        // Canonical owner bounds; never invent an end or roll it into the next day.
        return start >= end || end - start > TimeSpan.FromHours(24) || start > now.AddDays(7)
            ? new(null, null, "range") : new(start, end);
    }

    private static bool Minutes(Match match, string text, out int minutes)
    {
        minutes = 0;
        var hour = int.Parse(match.Groups["hour"].Value, CultureInfo.InvariantCulture);
        var minute = match.Groups["minute"].Success ? int.Parse(match.Groups["minute"].Value, CultureInfo.InvariantCulture) : 0;
        if (hour > 23 || minute > 59) return false;
        var meridiem = match.Groups["meridiem"].Value;
        var morning = Regex.IsMatch(text, @"\b(?:sang|morning)\b");
        var afternoon = Regex.IsMatch(text, @"\b(?:chieu|toi|afternoon|evening)\b");
        if (morning && afternoon) return false;
        if (meridiem.Length > 0)
        {
            if (hour is < 1 or > 12 || morning && meridiem == "pm" || afternoon && meridiem == "am") return false;
            hour = hour % 12 + (meridiem == "pm" ? 12 : 0);
        }
        else if (morning && hour >= 12) return false;
        else if (hour is >= 1 and <= 6 && match.Groups["hour"].Value.Length != 2 && !morning && !afternoon) return false;
        else if (afternoon && hour is >= 1 and < 12) hour += 12;
        minutes = hour * 60 + minute;
        return true;
    }

    private static bool Instant(string text, out DateTimeOffset value)
    {
        value = default;
        return Regex.IsMatch(text, @"^\d{4}-\d{2}-\d{2}t\d{2}:\d{2}(?::\d{2}(?:\.\d{1,7})?)?(?:z|[+-]\d{2}:\d{2})$") &&
            DateTimeOffset.TryParse(text.ToUpperInvariant(), CultureInfo.InvariantCulture, DateTimeStyles.None, out value);
    }
}
