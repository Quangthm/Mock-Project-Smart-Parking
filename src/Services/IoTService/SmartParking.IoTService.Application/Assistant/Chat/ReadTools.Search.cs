using SmartParking.IoTService.Application.Assistant.Guest;

namespace SmartParking.IoTService.Application.Assistant.Chat;

public sealed partial class ReadTools
{
    private async Task<GuestReply> Search(Guid account, Conversation conversation, string text, SearchOrigin? origin,
        Func<CancellationToken, Task> dispatch, CancellationToken ct)
    {
        Require(account);
        var english = conversation.Locale == "en";
        if (PlaceClarification(text, english, clock.GetUtcNow()) is { } place) return place;
        // Continuation is intentionally disabled until an effective query can be retained safely.
        if (Normalize(text) is "more parking" or "tim bai tiep theo")
            return Reply("clarification", english ? "Next page is unavailable. Please start a new search." : "Trang tiếp theo chưa được hỗ trợ. Bạn hãy bắt đầu tìm mới.");
        if (VehicleClarification(text, origin, english, clock.GetUtcNow()) is { } vehicle) return vehicle;
        var intent = ParkingSearchParser.Parse(text, origin, clock.GetUtcNow());
        if (intent.Query is not { } query) return Reply("clarification", intent.Clarification(english));
        if (!options.Search)
            return Reply("unavailable", english ? "Live parking search is unavailable." : "Tra cứu bãi đỗ hiện chưa khả dụng.");
        try
        {
            await dispatch(ct);
            Require(account);
            ct.ThrowIfCancellationRequested();
            var page = await owner.Search(query, null, ct);
            Require(account);
            var cards = page.Items.Select(site => (object)new ParkingCard("parking", site, page.AsOf, query.StartAt, query.EndAt, query.VehicleType)).ToArray();
            return Reply(page.Items.Length == 0 ? "empty" : "answered",
                page.Items.Length == 0
                    ? (english ? "No published site name matched within the selected area and filters. Try expanding the search radius or changing the filters." : "Không có tên bãi đã công bố nào khớp trong khu vực và bộ lọc hiện tại. Bạn có thể mở rộng bán kính hoặc thay đổi bộ lọc rồi tìm lại.")
                    : (english ? "Parking search results from SmartPark. Advisory only; select a real slot and review a fresh quote before booking." : "Kết quả tìm bãi do SmartPark cung cấp, chỉ để tham khảo. Bạn cần chọn ô đỗ thật và xem báo giá mới trước khi đặt."), cards);
        }
        catch (OwnerReadFailure error)
        {
            return Reply(error.Code, error.Code switch
            {
                "invalid" or "validation_failed" => english ? "The parking search API rejected the filters. Check the location, filters and time range." : "API tìm bãi từ chối bộ lọc. Hãy kiểm tra vị trí, bộ lọc và khung giờ.",
                "invalid_cursor" => english ? "The search cursor is invalid for these filters. Please start a new search." : "Mã trang không hợp lệ với bộ lọc này. Bạn hãy tìm lại từ đầu.",
                "search_changed" => english ? "Search results have changed. Please start again from page one." : "Kết quả tìm bãi đã thay đổi. Bạn hãy tìm lại từ trang đầu.",
                "cursor_expired" => english ? "The search page has expired. Please start a new search." : "Trang tìm kiếm đã hết hạn. Bạn hãy bắt đầu tìm mới.",
                "login_required" => english ? "Please sign in again to continue." : "Bạn hãy đăng nhập lại để tiếp tục.",
                "forbidden" => english ? "Your account cannot access this search." : "Tài khoản của bạn không có quyền tra cứu này.",
                "rate_limit" => english ? "Too many parking searches. Please wait before trying again." : "Bạn đã tìm bãi quá nhiều lần. Hãy đợi một chút rồi thử lại.",
                "timeout" => english ? "The parking search API timed out. Please try again." : "API tìm bãi phản hồi quá thời gian chờ. Bạn có thể thử lại.",
                _ => english ? "Parking search dependencies are unavailable. Please try again later." : "Dịch vụ dữ liệu tìm bãi đang gián đoạn. Bạn hãy thử lại sau."
            });
        }
    }

    public static GuestReply? PlaceClarification(string text, bool english, DateTimeOffset now)
    {
        if (Knowledge.ProviderPrivacy.Unsafe(text) || ParkingPlaceRequest.Parse(text) is not { } place) return null;
        if (!place.Valid) return Reply("clarification", english
            ? "Enter a place name of at most 100 characters, or use current location."
            : "Hãy nhập tên địa điểm tối đa 100 ký tự hoặc dùng vị trí hiện tại.");
        var intent = ParkingSearchParser.Parse(place.SearchMessage, null, now);

        return Reply("clarification", (english
            ? "Choose a place from the suggestions to search around. "
            : "Hãy chọn một địa điểm trong các gợi ý để tìm bãi xung quanh. ") + intent.Clarification(english),
            actions: [new GuestAction("origin_place_query", Query: place.Query, SearchMessage: place.SearchMessage)]);
    }

    public static GuestReply? VehicleClarification(string text, SearchOrigin? origin, bool english, DateTimeOffset now)
    {
        // Preserve existing vague availability/FAQ guidance. Quick replies accompany explicit live searches.
        if (!System.Text.RegularExpressions.Regex.IsMatch(Normalize(text), @"^(?:(?:giup toi |toi muon )?tim bai\b|(?:please |help me )?(?:find|search) (?:car |motorcycle )?parking\b)")) return null;
        if (Knowledge.ProviderPrivacy.Unsafe(text) || !ParkingSearchParser.Parse(text, origin, now).Problems.Contains("vehicle")) return null;
        return Reply("clarification", english ? "Are you looking for car or motorcycle parking?" : "Bạn muốn tìm bãi cho ô tô hay xe máy?",
            actions: [new GuestAction("parking_vehicle_query", SearchMessage: text)]);
    }
}
