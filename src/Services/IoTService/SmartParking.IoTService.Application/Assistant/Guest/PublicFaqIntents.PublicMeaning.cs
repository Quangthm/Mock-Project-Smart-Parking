using System.Text.RegularExpressions;

namespace SmartParking.IoTService.Application.Assistant.Guest;

internal static partial class PublicFaqIntents
{
    // These are policy questions with a public subject and a question about the relationship
    // between two facts. Run only after Guest's request and scope checks.
    internal static string? MatchPublicMeaning(string message, string question, IReadOnlyList<PublicArticle>? articles)
    {
        if (articles is null || message.Length > 320 || message.Any(char.IsDigit) || AdditionalAction().IsMatch(question))
            return null;
        var text = $" {question} ";
        if (PublicAccountVerification().IsMatch(question))
            return articles.Any(article => article.Id == AccountPolicy.ArticleId) ? AccountPolicy.Id : null;
        if (GuestIntents.ContainsExplicitSecrets(message, text) || !IsPublicQuestion(text)) return null;

        var matches = PublicMeaningRoutes(text).Where(route => articles.Any(article => article.Id == route.ArticleId))
            .DistinctBy(route => route.Id).Take(2).ToArray();
        return matches.Length == 1 ? matches[0].Id : null;
    }

    private static bool IsPublicQuestion(string text) => Has(text, "what", "where", "how", "who", "which", "why",
        "should", "can", "does", "do", "is", "will", "whether", "the nao", "vi sao", "muc nao", "nao", "ra sao", "khong",
        "co nghia", "co phai", "co duoc", "duoc tinh", "doi chieu gi", "thuoc", "khi nao");

    private static IEnumerable<PublicFaqRoute> PublicMeaningRoutes(string text)
    {
        var brand = Has(text, "smartpark", "smart park");
        var parking = Has(text, "parking", "parked", "car park", "gui xe", "do xe", "bai do", "bai xe", "vao bai", "o do");
        var location = parking || Has(text, "den bai", "ra bai", "cong bai");
        var passes = Has(text, "parking pass", "pass", "annual pass", "goi do xe", "goi gui xe", "goi thang", "goi nam");
        var reservation = Has(text, "parking reservation", "reservation", "booking", "dat cho", "giu cho", "dat bai xe");
        var notice = Has(text, "notice", "notification", "message", "reminder", "thong bao", "gui tin", "tin nhan");

        if ((parking || brand) && Has(text, "bike", "bicycle", "motorbikes", "scooter", "motorcycle", "xe may", "xe dap") &&
            Has(text, "car", "cars", "bicycle", "bicycles", "motorbike", "motorbikes", "o to", "xe hoi", "xe may") &&
            Has(text, "support", "cover", "capacity", "nhan", "tiep nhan", "suc chua") &&
            !Has(text, "right now", "currently available", "hien tai con cho", "luc nay con cho")) yield return VehicleSupport;
        if (Has(text, "smartpark assistant", "tro ly", "guest chat") && Has(text, "guest", "signed out", "without signing in", "chua dang nhap", "khach") &&
            Has(text, "features", "capabilities", "do", "help", "chuc nang", "lam duoc", "ho tro")) yield return HelpLimits;
        if (Has(text, "guest chat", "guest history", "hoi thoai khach", "lich su chat khach") &&
            Has(text, "carry", "import", "transfer", "copy", "retain", "chuyen", "nhap", "luu")) yield return GuestHistory;
        if ((parking || brand) && Has(text, "preferred space", "preferred bay", "preferred slot", "o uu tien", "o mong muon") &&
            Has(text, "guarantee", "guaranteed", "exact", "specific", "bat buoc", "dam bao", "phan dung")) yield return BookingMode;
        if ((parking || brand) && reservation && Has(text, "zero", "no charge", "no money due", "bang khong", "khong phat sinh tien") &&
            Has(text, "confirmation", "confirm", "payment provider", "xac nhan", "nha cung cap thanh toan")) yield return ZeroPricedBooking;
        if ((parking || brand) && Has(text, "map", "ban do") && Has(text, "straight line", "duong thang") &&
            Has(text, "drive", "driving", "route distance", "lai xe", "quang duong", "thoi gian di chuyen")) yield return MapDistance;
        if (location && Has(text, "arrival deadline", "arrival cutoff", "han den", "moc den") &&
            Has(text, "on time", "no show", "vang mat", "dung gio", "dung moc")) yield return Arrival;
        if (location && Has(text, "space", "capacity", "suc chua", "o do") && Has(text, "release", "released", "giai phong") &&
            Has(text, "exit", "gate", "barrier", "depart", "cong", "thanh chan", "roi bai")) yield return Departure;
        if ((parking || brand) && passes && Has(text, "closure", "closed", "shutdown", "ngung hoat dong", "tam dong", "ngung phuc vu") &&
            Has(text, "expiry", "expiration", "refund", "unused", "unused time", "thoi han", "het han", "con han", "hoan", "chua dung")) yield return PassClosure;
        if (parking && passes && Has(text, "bay", "spot", "capacity", "space", "cho trong", "o trong", "giu cho", "suc chua") &&
            Has(text, "car is away", "vehicle is away", "while away", "hold a space", "guarantee", "giu rieng", "xe o ngoai", "dam bao")) yield return PassEntitlement;
        if ((parking || brand) && notice && Has(text, "renewal", "renew", "gia han", "noi them ky") &&
            Has(text, "automatically", "auto renew", "tu gia han", "tu noi", "tu tru tien")) yield return NoticeRenewal;
        if (location && Has(text, "alternative space", "alternative bay", "o thay the", "o do duoc phan", "o da phan") &&
            Has(text, "wrong space", "wrong bay", "ghi sai o", "gay nham o", "ghi nhan sai") &&
            Has(text, "appeal", "report", "evidence", "review", "phan anh", "doi chieu", "bang chung")) yield return IncorrectCharge;
        if (parking && Has(text, "reallocation", "reassign", "phan lai", "phan o") &&
            Has(text, "retry", "retrying", "connection", "loi ket noi", "gui lai") &&
            Has(text, "count", "limit", "additional request", "tinh them", "luot yeu cau")) yield return Alternative;
        if ((parking || brand) && Has(text, "search", "tim bai", "tim kiem") && Has(text, "failed to load", "didn t load", "khong tai", "loi tai") &&
            Has(text, "no results", "no facilities", "no lots", "empty results", "khong co ket qua", "khong tim thay bai")) yield return LookupFailure;
        if ((parking || brand) && Has(text, "payment", "transaction", "thanh toan", "chuyen khoan") &&
            Has(text, "redirect", "redirect page", "screenshot", "trang chuyen huong", "anh chup") &&
            Has(text, "enough", "proof", "went through", "verified", "co du", "xac minh", "du bang chung")) yield return PaymentPending;
        if ((parking || brand) && notice && Has(text, "confirmation", "booking", "reservation", "xac nhan", "dat cho", "giu cho") &&
            Has(text, "didn t arrive", "did not arrive", "lack of a message", "no notification", "chua nhan", "khong thay", "chua toi") &&
            Has(text, "recorded", "conclude", "check", "that mean", "ghi nhan", "xac dinh", "kiem tra")) yield return Notice;
        if (brand && Has(text, "owner", "chu bai", "doi tac") && Has(text, "second", "additional", "them bai", "bai bo sung") &&
            Has(text, "rejects", "reject", "rejected", "denied", "tu choi") &&
            Has(text, "already run", "current facility", "existing", "dang hoat dong", "bai hien tai", "bai khac")) yield return SiteApproval;
        if (brand && reservation && Has(text, "overlapping", "overlap", "chong lan", "trung khung gio") &&
            Has(text, "same vehicle", "registered vehicle", "one vehicle", "mot xe", "cung xe")) yield return BookingOverlap;
        if ((parking || brand) && Has(text, "free parking threshold", "free threshold", "nguong mien phi") &&
            Has(text, "covered by a pass", "pass covered", "goi bao phu", "duoc goi bao")) yield return FreeThreshold;
        if ((parking || brand) && Has(text, "arrival", "arrived", "driver arrived", "da den", "vao bai") &&
            Has(text, "gps", "location signal", "vi tri dien thoai") &&
            Has(text, "confirmation", "confirm", "deadline", "xac nhan", "han den")) yield return Arrival;
        if ((parking || brand) && Has(text, "lost ticket", "ticket is lost", "lost parking ticket", "mat ve", "that lac ve") &&
            Has(text, "fee", "applied", "plate", "phi", "bien so", "doi chieu")) yield return LostTicket;
        if (brand && Has(text, "parking partner", "owner registration", "doi tac bai", "chu bai") &&
            Has(text, "vneid", "identity verification", "xac minh danh tinh") &&
            Has(text, "simulated", "official", "government", "mo phong", "chinh thuc")) yield return OwnerOnboarding;
        if ((parking || brand) && Has(text, "notification", "notice", "thong bao") &&
            Has(text, "replace checking", "substitute", "thay the", "du de ket luan") &&
            Has(text, "official status", "transaction status", "trang thai", "giao dich")) yield return Notice;
        if (brand && Has(text, "cancellation policy", "voluntary cancellation", "huy tu nguyen", "chinh sach huy") &&
            Has(text, "already in progress", "never used", "dang do"))
            yield return CancellationSteps;
        if (brand && Has(text, "cancellation policy", "voluntary cancellation", "huy tu nguyen", "chinh sach huy") &&
            Has(text, "eligible money", "already collected", "da thu", "chua thanh toan")) yield return Refund;
        if (brand && Has(text, "chat assistant", "tro ly") && Has(text, "offline", "outage", "mat ket noi", "khong hoat dong") &&
            Has(text, "account has been locked", "account locked", "session expired", "tai khoan bi khoa", "het phien")) yield return LookupFailure;
        if ((parking || brand) && Has(text, "hourly", "per night", "theo gio", "theo dem") &&
            Has(text, "compare", "total", "so sanh", "tong tien") && Has(text, "map", "search", "ban do", "tim bai")) yield return DiscoveryNavigation;
    }

    [GeneratedRegex(@"\A(?:if i reset my (?:smart ?park )?password will i still (?:be asked for|need|have to enter) (?:an |the |my )?(?:authenticator|totp) code(?: when i sign in)?|(?:neu )?doi so dien thoai (?:cua )?(?:tai khoan )?smart ?park (?:thi )?(?:so moi )?co can (?:qua buoc )?xac minh lai khong)\z", RegexOptions.CultureInvariant)]
    private static partial Regex PublicAccountVerification();
}
