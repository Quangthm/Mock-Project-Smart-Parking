using System.Text.RegularExpressions;

namespace SmartParking.IoTService.Application.Assistant.Guest;

internal static partial class GuestBookingPreparationAnswer
{
    internal static string? FromPublishedArticle(PublicArticle article, bool english)
    {
        // The concise answer relies on these specific facts from the approved booking article.
        if (!article.Vi.Contains("Sức chứa ô tô và xe máy được tính riêng", StringComparison.Ordinal) ||
            !article.Vi.Contains("thời gian bắt đầu/kết thúc", StringComparison.Ordinal) ||
            !article.Vi.Contains("Theo ô ghi nhận ô mong muốn theo khả năng đáp ứng. Theo khu vực dùng phạm vi khu đã chọn.", StringComparison.Ordinal)) return null;

        const string vietnamese = "1. Loại xe: Sức chứa ô tô và xe máy được tính riêng. Ví dụ, nếu bạn đi ô tô thì bãi chỉ nhận xe máy không phù hợp.\n" +
              "2. Thời gian: Kiểm tra giờ bắt đầu và kết thúc để lịch đặt bao trọn khoảng bạn cần đỗ.\n" +
              "3. Bãi đỗ: Hình thức đặt quyết định phạm vi đặt chỗ, như khu vực hoặc sức chứa của bãi. Ô ưu tiên chỉ là ô mong muốn, tùy khả năng đáp ứng. Kiểm tra điều khoản trước khi xác nhận.";
        if (!english) return vietnamese;
        return article.SourceLocale == "vi"
            ? "The answer is currently available in Vietnamese only.\n\n" + vietnamese
            : "1. Vehicle type: Car and motorcycle capacity are separate. For example, if you are driving a car, a lot that supports only motorcycles cannot serve that booking.\n" +
              "2. Booking time: Check the start and end times so the booking covers your planned stay.\n" +
              "3. Facility: The booking mode determines the scope, such as an area or compatible capacity. A preferred slot is a request subject to availability. Check the terms before confirming.";
    }

    internal static bool MatchesRequestedFormat(string content, bool english)
    {
        var lines = content.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var headings = english
            ? new[] { "1. Vehicle type:", "2. Booking time:", "3. Facility:" }
            : new[] { "1. Loại xe:", "2. Thời gian:", "3. Bãi đỗ:" };
        return lines.Length == headings.Length && lines.Zip(headings).All(pair =>
            pair.First.StartsWith(pair.Second, StringComparison.OrdinalIgnoreCase) &&
            pair.First.Length > pair.Second.Length && pair.First.Length <= 320 &&
            !ExtraNumberedPoint().IsMatch(pair.First[pair.Second.Length..])) &&
            lines.Any(line => Hypothetical().IsMatch(line));
    }

    [GeneratedRegex(@"(?:^|\s)\d+[.)]\s+", RegexOptions.CultureInvariant)]
    private static partial Regex ExtraNumberedPoint();

    [GeneratedRegex(@"(?:Ví dụ|For example),?\s+(?:nếu|if)\s+.{8,}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Hypothetical();
}
