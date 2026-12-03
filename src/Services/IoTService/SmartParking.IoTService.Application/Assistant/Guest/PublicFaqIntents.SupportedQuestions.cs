namespace SmartParking.IoTService.Application.Assistant.Guest;

internal static partial class PublicFaqIntents
{
    internal static string? MatchSupportedQuestion(string message, string question, IReadOnlyList<PublicArticle>? articles)
    {
        if (articles is null || message.Length > 320 || message.Any(char.IsDigit) ||
            GuestIntents.ContainsExplicitSecrets(message, $" {question} ")) return null;

        var matches = SupportedRoutes($" {question} ").Where(route => articles.Any(item => item.Id == route.ArticleId))
            .DistinctBy(route => route.Id).Take(2).ToArray();
        return matches.Length == 1 ? matches[0].Id : null;
    }

    private static IEnumerable<PublicFaqRoute> SupportedRoutes(string text)
    {
        var parking = Has(text, "parking", "parked", "car park", "car parks", "garage", "gui xe", "do xe", "bai do", "bai xe", "smartpark");
        var booking = Has(text, "booking", "reserve", "reservation", "reserved", "dat cho", "giu cho", "dat truoc", "luot dat", "suat do");
        if (parking && booking && Has(text, "horizon", "days ahead", "dat truoc mac dinh", "booking window", "how early can", "how far ahead") &&
            Has(text, "standard", "default", "publish", "mac dinh", "toi da", "limit", "how far ahead", "how early can")) yield return Advance;
        if (parking && booking && Has(text, "booking horizon", "when is the earliest", "som nhat tu luc nao", "som toi da", "may ngay so voi ngay den")) yield return Advance;
        if (parking && booking && Has(text, "duration range", "length of a stay", "maximum duration", "longest stay", "max duration", "thoi luong toi da") &&
            Has(text, "default", "maximum", "longest", "max duration", "toi da")) yield return MaximumDuration;
        if (parking && booking && Has(text, "minimum stay", "shortest stay", "minimum duration", "toi thieu")) yield return MinimumDuration;
        if (parking && booking && Has(text, "gioi han mac dinh", "default limit") && Has(text, "lien mach", "in one stay", "single stay") &&
            Has(text, "bao nhieu gio", "how many hours")) yield return MaximumDuration;
        if (parking && booking && Has(text, "ngan nhat", "shortest") && Has(text, "dai nhat", "longest")) yield return MaximumDuration;
        if (parking && booking && Has(text, "swap", "switch to", "doi xe", "doi loai xe") &&
            Has(text, "scooter", "motorbike", "motorcycle", "xe may", "o to") &&
            Has(text, "zone", "facility", "parking location", "khu vuc", "chon bai")) yield return VehicleChange;
        if ((parking || Has(text, "suitable lot", "bai phu hop")) &&
            (booking || Has(text, "confirming the reservation", "chot cho")) &&
            Has(text, "walk me through", "final review", "booking form", "reservation form", "vao form", "cac buoc", "chon khung gio", "nhung buoc nao", "what are the steps") &&
            Has(text, "form", "steps", "filter", "xac nhan", "chot cho")) yield return StartBooking;
        if ((parking || booking) && Has(text, "refund", "hoan tien", "hoan phi") && Has(text, "approved", "chap thuan", "da duyet", "authorization", "approval") &&
            Has(text, "same", "does", "means", "proof", "distinction", "difference", "co nghia", "dong nghia", "quy trinh", "da xac nhan") &&
            Has(text, "bank", "payout", "completion", "paid", "payment", "tien ve", "chuyen khoan", "thuc tra")) yield return RefundStatus;
        if (parking && Has(text, "payment", "charge", "transaction", "thanh toan", "giao dich", "tra them") &&
            Has(text, "unverified", "not verified", "unconfirmed", "pending confirmation", "no final status", "prove", "chua xac minh", "cho xac minh", "treo xac nhan") &&
            Has(text, "debit", "deducted", "went down", "da tru", "tru tien", "second payment", "second time", "pay again", "tra lai", "tra lan nua")) yield return PaymentPending;
        if ((parking || Has(text, "lot can accept", "lot accepts")) &&
            Has(text, "khong dat truoc", "chua dat truoc", "khong giu cho", "without a reservation", "without booking", "without reserving") &&
            Has(text, "walk in", "show up", "drive up", "gui theo luot", "vao gui", "gui luon")) yield return WalkIn;
        if (parking && Has(text, "monthly parking pass", "annual parking pass", "yearly parking pass", "thang cua minh", "the gui o to theo thang") &&
            Has(text, "voluntarily ending", "early cancellation", "cancel", "huy", "ket thuc goi")) yield return PassRefund;
        if (parking && Has(text, "goi do xe thang", "goi gui xe thang", "monthly parking pass", "annual parking pass") &&
            Has(text, "dung goi", "huy goi", "cancel", "ending") &&
            Has(text, "quyen cua goi", "don tuong lai", "future reservations", "dependent bookings")) yield return PassRefund;
        if ((parking || Has(text, "bai tam ngung phuc vu", "bai ngung phuc vu")) &&
            Has(text, "parking pass", "monthly pass", "goi thang", "goi nam", "goi gui xe", "the gui o to theo thang") &&
            Has(text, "closes", "temporary outage", "ngung hoat dong", "ngung phuc vu", "dong cua tam", "bai tam dong")) yield return PassClosure;
        if ((parking || booking) && Has(text, "overrun", "reserved time finished", "past the reserved end", "het gio dat",
                "beyond the end time", "after the reservation ends", "lay xe phan do them") &&
            Has(text, "fee", "charge", "priced", "phi")) yield return Overstay;
        if ((parking || Has(text, "xe toi", "xe minh", "lay xe", "the car is parked")) &&
            Has(text, "qua gio ket thuc da dat", "sau gio ket thuc da dat", "past the booked end") &&
            Has(text, "tinh phi", "quy tac", "how is", "charges")) yield return Overstay;
        if (parking && booking && Has(text, "grace deadline", "arrival deadline", "marked absent", "no show", "han den", "tinh vang mat") &&
            Has(text, "arrive", "arrived", "arrival", "running late", "miss the start", "den tre", "den muon")) yield return Arrival;
        if ((parking || booking) && Has(text, "late arrival tolerance", "dung sai den tre") &&
            Has(text, "isn t enabled", "not enabled", "disabled", "khong bat", "khi tat")) yield return Arrival;
        if (parking && booking && Has(text, "after the booked arrival time", "after the scheduled arrival", "sau gio den da dat") &&
            Has(text, "normally happens", "what happens", "show up", "bi tinh vang mat")) yield return Arrival;
        if (parking && Has(text, "release that parking space", "space is released", "giai phong o do", "giai phong cho do") &&
            Has(text, "still inside", "actually", "actual departure", "van trong bai", "xe roi bai")) yield return Departure;
        if ((parking || Has(text, "nho bai")) && Has(text, "exit arm", "exit barrier", "gate on the way out", "thanh chan loi ra", "barie", "cong ra") &&
            Has(text, "stays down", "remains closed", "still shut", "van ha", "khong nang", "khong mo") &&
            Has(text, "payment", "paid", "thanh toan", "tra tien", "tra phi")) yield return Exit;
        if ((parking || Has(text, "vao bai", "loi vao bai")) && Has(text, "parking entrance", "cong vao", "loi vao", "entry reference") &&
            Has(text, "plate", "bien", "entry reference", "ma ve", "ve gui", "qr", "ticket") &&
            Has(text, "disagree", "does not match", "can t match", "won t scan", "khong doc duoc", "khong khop", "khong nhan", "doc bien khac", "doi chieu")) yield return EntryIssue;
        if (parking && Has(text, "entry gate opens", "cong vao mo", "mo cong vao") &&
            Has(text, "recorded my arrival", "recorded entry", "ghi nhan da den", "ghi nhan xe da vao")) yield return EntryConfirmation;
        if ((parking || Has(text, "parking space", "parking bay", "o do")) &&
            Has(text, "space is occupied and reserved", "occupied and protected", "vua co xe vua duoc bao ve", "vua occupied vua reserved") &&
            Has(text, "both labels", "at the same time", "dong thoi", "hai nhan")) yield return ParkingSpaceStatus;
        if (parking && Has(text, "parking map", "tren ban do", "ban do smartpark") &&
            Has(text, "filter", "search near", "manually entered", "tu go", "cac buoc", "gps", "starting point")) yield return DiscoveryNavigation;
        if (parking && Has(text, "map", "ban do") && Has(text, "starting address", "starting point", "diem xuat phat") &&
            Has(text, "enter", "use", "nhap", "chon")) yield return DiscoveryNavigation;
        if (parking && Has(text, "map", "ban do") && Has(text, "marker", "map pin", "bieu tuong cua bai", "bieu tuong bai") &&
            Has(text, "hold a space", "reserves a space", "giu cho")) yield return DiscoveryNavigation;
        if (parking && Has(text, "browse car parks", "search for parking", "tim bai") &&
            Has(text, "address i type", "enter an address", "nhap dia chi", "tu go")) yield return DiscoveryNavigation;
        if (parking && Has(text, "parking ticket", "parking stub", "phieu gui xe", "ve gui xe") &&
            Has(text, "lost", "went missing", "misplaced", "de lac", "that lac", "mat") &&
            Has(text, "verify", "attendant", "bien so", "nhan vien", "doi chieu")) yield return LostTicket;
        if ((parking || booking || Has(text, "dat xong")) && Has(text, "confirmation", "notification", "reminder", "tin bao", "thu bao", "thong bao", "message") &&
            Has(text, "never arrives", "never showed up", "did not arrive", "no message arrived", "chua thay", "khong thay") &&
            Has(text, "verify", "check", "mo man hinh", "doi chieu", "sao biet")) yield return Notice;
        if ((parking || booking) && Has(text, "lich dat", "danh sach dat cho", "reservation list", "booking history", "reservation history") &&
            Has(text, "loading error", "quay vong", "khong tai", "does not load", "not loading", "offline") &&
            Has(text, "no parking bookings", "khong co", "bien mat", "how", "lam sao", "empty")) yield return BookingUnavailable;
        if (parking && Has(text, "parking payment", "parking charge", "parking transaction", "giao dich", "thanh toan") &&
            Has(text, "receipt", "invoice", "proof of payment", "hoa don", "chung tu") &&
            Has(text, "where", "which part", "which page", "driver normally", "cho nao", "lay ban pdf")) yield return Invoice;
        if ((parking || Has(text, "o do thay the", "cho do thay the")) && Has(text, "alternative offer", "replacement offer", "de nghi", "phuong an thay the") &&
            Has(text, "deadline", "expires", "het thoi han", "het han") &&
            Has(text, "accept", "valid", "chap nhan", "hieu luc")) yield return Alternative;
        if (Has(text, "smartpark", "smartparking") && Has(text, "account recovery", "khoi phuc tai khoan") &&
            Has(text, "authenticator", "old device", "xac thuc")) yield return Recovery;
        if (Has(text, "smartpark", "smartparking") && Has(text, "vehicle categories", "vehicle classes", "supported vehicle types", "nhom phuong tien") &&
            Has(text, "support", "can park", "ho tro", "tiep nhan")) yield return VehicleSupport;
        if (parking && Has(text, "cars and motorbikes", "cars and motorcycles", "o to va xe may") &&
            Has(text, "same parking capacity", "share capacity", "dung chung suc chua")) yield return VehicleSupport;
    }
}
