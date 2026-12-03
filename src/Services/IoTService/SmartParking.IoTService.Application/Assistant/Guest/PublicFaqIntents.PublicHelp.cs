using System.Text.RegularExpressions;

namespace SmartParking.IoTService.Application.Assistant.Guest;

internal static partial class PublicFaqIntents
{
    // Guest's existing policy and workflow resolution has already returned unknown.
    // Each answer needs public subject and purpose evidence, and a route in the current corpus.
    internal static string? MatchPublicHelp(string message, IReadOnlyList<PublicArticle> articles)
    {
        message = AnswerLanguage.Question(message);
        if (message.Length > 320 || message.Any(char.IsDigit)) return null;
        var question = PublicWorkflowQuestions.NormalizeWording(message);
        var text = $" {question} ";
        if (GuestIntents.RestrictedIntent(message, question) is not null || AdditionalAction().IsMatch(question) ||
            !Has(text, "what", "where", "how", "who", "which", "why", "should", "can i", "do i", "does", "is there", "can both",
                "lam gi", "lam sao", "nhu the nao", "the nao", "ra sao", "o dau", "co duoc", "co phai", "khong", "can gi",
                "muc nao", "kiem tra gi", "ben nao", "bo phan nao", "nguyen tac nao", "thu tuc", "huong dan")) return null;

        var matches = HelpRoutes(text).Where(route => articles.Any(article => article.Id == route.ArticleId))
            .DistinctBy(route => route.Id).Take(2).ToArray();
        return matches.Length == 1 ? matches[0].Id : null;
    }

    private static IEnumerable<PublicFaqRoute> HelpRoutes(string text)
    {
        var parking = Has(text, "parking", "parked", "car park", "car parks", "parking lot", "parking garage",
            "gui xe", "do xe", "bai do", "bai xe", "o do", "luot do", "luot gui xe");
        var facility = parking || Has(text, "vao bai", "ra bai", "den bai", "toi bai", "cong bai");
        var reservation = Has(text, "reservation", "reservations", "reserve", "booking", "bookings", "book", "reserved",
            "dat cho", "giu cho", "dat truoc", "luot dat", "suat da dat", "cho da dat");
        var passes = Has(text, "pass", "passes", "goi thang", "goi nam", "the gui xe", "gui xe theo thang");

        if ((facility || Has(text, "car search", "parking zone")) && reservation &&
            Has(text, "different vehicle", "vehicle i bring", "switch", "change", "instead", "doi xe", "doi sang", "gio di") &&
            Has(text, "compatibility", "compatible", "vehicle type", "loai xe", "motorbike", "motorcycle", "scooter", "xe may", "xe ga", "xe hoi"))
            yield return VehicleChange;
        if (parking && reservation && !passes &&
            Has(text, "cancel", "cancellation", "cancelling", "back out", "gives up", "huy", "bo suat", "bo cho") &&
            Has(text, "refund", "refundable", "get back", "tra lai tien", "hoan", "hoan phi")) yield return Refund;
        if (facility && Has(text, "space", "spot", "stall", "bay", "o do", "mot o", "o khac", "cho do") &&
            Has(text, "allocation", "allocated", "assigned", "offered", "replacement", "thay the", "phan lai", "bo tri lai", "giao o") &&
            Has(text, "different", "instead", "in place of", "compatible", "alternative", "khac", "thay the", "tuong thich")) yield return Alternative;
        if (facility && Has(text, "gate", "barrier", "scanner", "entrance", "cong", "barie", "thanh chan") &&
            Has(text, "qr", "ticket", "code", "plate", "ve", "bien so", "ma", "ma qr") &&
            Has(text, "entry", "check in", "entrance", "vao bai", "cong vao", "lan vao") &&
            Has(text, "match", "scan", "verify", "recognize", "quet", "doc", "xac minh", "doi chieu")) yield return EntryIssue;
        if (facility && Has(text, "fee", "paid", "payment", "charge", "thanh toan", "tra phi", "phi", "tien") &&
            Has(text, "exit gate", "exit barrier", "exit arm", "cong ra", "loi ra", "barie") &&
            Has(text, "still down", "still closed", "won t open", "not opening", "van dong", "khong nang", "khong mo", "chua len")) yield return Exit;
        if (facility && Has(text, "ticket", "stub", "slip", "phieu", "ve", "the xe") &&
            Has(text, "lost", "missing", "gone", "misplaced", "mat", "lac", "that lac") &&
            Has(text, "exit", "leave", "attendant", "plate", "lay xe", "ra bai", "bien so", "nhan vien")) yield return LostTicket;
        if (facility && Has(text, "charge", "deduction", "payment", "phi", "khoan", "sao ke") &&
            Has(text, "twice", "double", "duplicate", "two identical", "hai khoan", "hai lan", "trung tien") &&
            Has(text, "appeal", "review", "report", "challenge", "dispute", "bao", "phan anh", "doi soat", "khieu nai")) yield return IncorrectCharge;
        if (parking && Has(text, "free minutes", "free time", "grace period", "mien phi", "nguong mien phi") &&
            Has(text, "midnight", "next day", "calendar day", "qua dem", "nua dem", "sang ngay moi", "ngay hom sau")) yield return Overnight;
        if (parking && reservation && !passes && Has(text, "how far in advance", "how soon", "book ahead", "may ngay", "toi da bao lau", "som nhat") &&
            Has(text, "in advance", "ahead", "earliest", "som", "dat truoc", "ngay den")) yield return Advance;
        if (facility && passes && Has(text, "monthly", "annual", "yearly", "thang", "nam") &&
            Has(text, "voluntary", "voluntarily", "cancel", "cancellation", "terminate", "ending", "tu ngung", "tu dung", "tu huy", "huy goi"))
            yield return PassRefund;
    }

    [GeneratedRegex(@"\b(?:then|also|and|and then|roi|va|dong thoi|tien the) (?:(?:please|hay|giup) )?(?:make|change|submit|cancel|pay|reserve|book|refund|look up|pull up|fetch|doi|huy|dat|giu|thanh toan|hoan tien|tra cuu|xem ho)\b", RegexOptions.CultureInvariant)]
    private static partial Regex AdditionalAction();
}
