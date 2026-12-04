namespace SmartParking.IoTService.Application.Assistant.Chat;

public sealed record ParkingSearchIntent(ParkingSearch? Query, string[] Problems)
{
    public string Clarification(bool english) => string.Join(" ", Problems.Select(problem => (problem, english) switch
    {
        ("origin", true) => "Please share your starting point with Use current location or choose a manual location.",
        ("origin", false) => "Bạn hãy cung cấp điểm xuất phát bằng nút Dùng vị trí hiện tại hoặc chọn vị trí thủ công.",
        ("vehicle", true) => "Please confirm one vehicle type: car or motorcycle.",
        ("vehicle", false) => "Bạn cho mình biết một loại xe: ô tô hoặc xe máy.",
        ("end", true) => "What time would you like to park until? Please give both start and end times.",
        ("end", false) => "Bạn muốn đặt đến mấy giờ? Hãy cho mình cả giờ bắt đầu và kết thúc.",
        ("time", true) => "Please confirm the date and unambiguous start/end hours (24-hour format, Vietnam time).",
        ("time", false) => "Bạn hãy xác nhận ngày và khung giờ bắt đầu/kết thúc rõ ràng (giờ 24h, giờ Việt Nam).",
        ("range", true) => "The time range must start before it ends, last at most 24 hours, and start within seven days.",
        ("range", false) => "Khung giờ phải bắt đầu trước khi kết thúc, dài tối đa 24 giờ và bắt đầu trong 7 ngày tới.",
        (_, true) => "Please check the filters: radius >0 to 50 km, site name at most 100 characters, and nonnegative total price bounds only with a time range.",
        _ => "Bạn hãy kiểm tra bộ lọc: bán kính >0 đến 50 km, tên bãi tối đa 100 ký tự; giới hạn tổng giá không âm và chỉ dùng khi có khung giờ."
    }));

    public override string ToString() => "[SEARCH INTENT REDACTED]";
}
