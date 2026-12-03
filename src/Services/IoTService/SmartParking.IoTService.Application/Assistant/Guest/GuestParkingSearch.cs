using SmartParking.IoTService.Application.Assistant.Chat;
using SmartParking.IoTService.Application.Assistant.Knowledge;

namespace SmartParking.IoTService.Application.Assistant.Guest;

public static class GuestParkingSearch
{
    public static async Task<GuestReply> Answer(GuestMessage request, IPublicParkingSearch? search, ReadToolOptions? options, TimeProvider clock, bool english, CancellationToken ct)
    {
        if (ProviderPrivacy.Unsafe(request.Message!)) return KnowledgeChatPipeline.SensitiveReply(request.RequestId, english);
        if (ReadTools.PlaceClarification(request.Message!, english, clock.GetUtcNow()) is { } place) return place with { RequestId = request.RequestId };
        if (ReadTools.VehicleClarification(request.Message!, request.Origin, english, clock.GetUtcNow()) is { } vehicle) return vehicle with { RequestId = request.RequestId };
        var intent = ParkingSearchParser.Parse(request.Message!, request.Origin, clock.GetUtcNow());
        if (intent.Query is not { } query) return Reply("clarification", (english ? "Search Parking: I cannot confirm live results until the search fields are complete. " : "Mình chưa thể xác nhận kết quả trực tiếp khi thiếu thông tin tìm kiếm (Search Parking). ") + intent.Clarification(english));
        if (search is null || options?.Search != true) return Reply("unavailable", english ? "Live parking search is unavailable." : "Tra cứu bãi đỗ hiện chưa khả dụng.");
        try
        {
            var page = await search.Search(query, ct);
            return Reply(page.Items.Length == 0 ? "empty" : "answered", page.Items.Length == 0
                ? english ? "No published parking matched this area and filters. Try a wider radius." : "Không có bãi công bố khớp khu vực và bộ lọc. Bạn có thể mở rộng bán kính."
                : english ? "SmartPark parking results, advisory only. Sign in to prepare a booking." : "Kết quả tìm bãi SmartPark chỉ để tham khảo. Đăng nhập để chuẩn bị đặt chỗ.",
                page.Items.Select(site => (object)new ParkingCard("parking", site, page.AsOf, query.StartAt, query.EndAt, query.VehicleType)).ToArray());
        }
        catch (OwnerReadFailure error)
        {
            return Reply(error.Code, english ? "Parking search could not complete. Please try again later." : "Chưa thể hoàn tất tìm bãi. Bạn hãy thử lại sau.");
        }
        GuestReply Reply(string outcome, string content, object[]? cards = null) => new(request.RequestId, "system", outcome, content, [], cards ?? [], []);
    }
}
