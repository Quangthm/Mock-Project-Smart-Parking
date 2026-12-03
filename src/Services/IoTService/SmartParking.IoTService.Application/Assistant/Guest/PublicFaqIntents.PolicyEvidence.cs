namespace SmartParking.IoTService.Application.Assistant.Guest;

internal static partial class PublicFaqIntents
{
    // The caller has separated record requests, commands and unrelated subjects. Require
    // evidence of the relationship being asked about and a passage in the active corpus.
    internal static string? MatchPolicyEvidence(string message, string question, IReadOnlyList<PublicArticle>? articles)
    {
        if (articles is null || message.Length > 320 || !PublicQuestionCharacters().IsMatch(message.Trim()))
            return null;
        var text = $" {question} ";
        if (GuestIntents.ContainsExplicitSecrets(message, text) || AdditionalAction().IsMatch(question) ||
            message.Any(char.IsDigit)) return null;
        var matches = PolicyRelationships(text).DistinctBy(route => route.Id).Take(2).ToArray();
        if (matches.Length != 1) return null;
        var route = matches[0];
        var article = articles.FirstOrDefault(candidate => candidate.Id == route.ArticleId);
        return article is not null && PublishedFaqPassages.Select(route.Id, article, AnswerLanguage.Detect(message) == "en") is not null
            ? route.Id : null;
    }

    private static IEnumerable<PublicFaqRoute> PolicyRelationships(string text)
    {
        var pass = Has(text, "goi thang", "goi nam", "ve thang", "ve nam", "the thang", "the nam", "monthly pass",
            "annual pass", "yearly pass", "monthly parking pass", "annual parking pass", "yearly parking pass");
        var facility = Has(text, "bai", "parking lot", "car park", "garage", "facility");
        var reservation = Has(text, "giu cho", "dat cho", "luot dat", "cho do", "booking", "reservation");
        var refund = Has(text, "hoan", "tra lai", "lay lai", "nhan lai", "refund", "refunded", "money back", "get back");
        var closed = Has(text, "dong cua", "dong han", "dong vinh vien", "tam dong", "ngung hoat dong", "ngung phuc vu",
            "closes", "closure", "shuts down", "shut down", "closed");
        if (pass)
        {
            if (facility && closed) yield return PassClosure;
            else if (Has(text, "huy", "bo goi", "ngung goi", "dung goi giua", "cancel", "cancelling", "end my pass",
                         "terminate", "give up") && (reservation || refund || Has(text, "giua ky", "giua chung", "mid term",
                         "prepayment", "prepaid parking", "before the period", "unused period", "phan tra truoc", "chua bat dau ky")))
                yield return PassRefund;
            else if (Has(text, "chua san", "chua cho", "giu san", "giu rieng", "giu cho rieng", "dam bao mot o", "danh rieng",
                         "nhuong cho", "o co dinh", "o rieng", "guaranteed space", "guarantee a space", "guarantee a spot",
                         "reserved space", "keep a space", "save a spot", "held for me", "dedicated spot", "move another car"))
                yield return PassEntitlement;
        }
        if (!pass && facility && reservation && refund &&
            Has(text, "bai huy", "bai phai huy", "bai khong the", "bai khong phuc vu", "bai danh", "su co tai bai",
                "garage cancelled", "garage canceled", "lot cancelled", "lot canceled", "facility cancelled", "facility canceled",
                "cannot provide", "can t honor", "cannot honor", "couldn t honor", "cannot honour", "unable to fulfil",
                "unable to honor", "unable to honour") &&
            Has(text, "khong the", "khong phuc vu", "hong", "hu", "su co", "dong cua", "cannot", "unable", "couldn t",
                "broken", "out of service", "closed", "breakdown")) yield return FacilityRefund;

        var gate = Has(text, "cong", "barie", "barrier", "gate", "thanh chan", "barrier arm");
        if (gate && Has(text, "mo", "nhac", "nang", "opens", "open", "opened", "up", "raised", "lifted") &&
            Has(text, "xe ra", "di ra", "da ra", "roi bai", "roi khoi bai", "giai phong cho", "xe da roi", "xe da ra", "ket thuc luot",
                "car left", "vehicle left", "car has left", "vehicle has left", "checked out", "actual exit", "exited", "departure", "free the space") &&
            !Has(text, "khong mo", "chua mo", "won t open", "remains closed", "stays closed")) yield return Departure;

        if (refund && Has(text, "duyet", "chap thuan", "phe duyet", "approved", "authorized", "authorised", "approval") &&
            Has(text, "tien ve", "tien da ve", "da ve tien", "nhan tien", "tien vao", "tien vo", "thuc tra", "chuyen tien",
                "paid out", "payout", "money back", "money arrived", "money is back", "money in", "in my account",
                "credited", "settled", "received the money")) yield return RefundStatus;

        var debited = Has(text, "tru tien", "bi tru", "da tru", "ghi no", "debited", "deducted", "charged", "money left",
            "money taken", "took the money");
        var pending = Has(text, "cho thanh toan", "dang cho", "dang xu ly", "chua xac nhan", "chua xac minh", "chua thanh toan",
            "pending", "unconfirmed", "not verified", "unpaid", "processing");
        if (debited && pending && Has(text, "tra lai", "tra them", "lan nua", "thanh toan lai", "bank", "ngan hang",
            "pay again", "retry", "pay twice", "second payment")) yield return PaymentPending;

        if (Has(text, "den tre", "den muon", "toi tre", "toi muon", "late arrival", "arriving late", "arrive late",
                "show up late", "showing up late") &&
            Has(text, "qua gio", "lo gio", "lo thoi gian", "lay xe muon", "lay xe tre", "overstaying", "overstay",
                "staying late", "leaving late", "staying longer", "past the end")) yield return ArrivalVsOverstay;

        if (Has(text, "mat ve", "roi ve", "lac ve", "lost ticket", "lost parking ticket", "lost my ticket", "lost the ticket",
                "misplaced my ticket", "ticket is missing") &&
            Has(text, "cong", "ve giu xe", "ve gui xe", "bien", "bien so", "plate", "parking", "attendant", "gate") &&
            Has(text, "phi", "phat", "cho ra", "doi chieu", "xac minh", "verify", "fee", "penalty", "release", "leave"))
            yield return LostTicket;
        if (Has(text, "ve", "ticket", "entry slip") && Has(text, "bien xe", "bien so", "plate", "registration") &&
            Has(text, "khong khop", "sai lech", "mot dang", "mot neo", "mismatch", "differs", "doesn t match",
                "do not match", "don t match", "different plate")) yield return EntryIssue;

        if (Has(text, "bien so", "gan bien", "license plate", "licence plate", "number plate", "plate") &&
            Has(text, "tai khoan khac", "tai khoan nguoi khac", "another account", "different account", "someone else") &&
            Has(text, "tranh chap", "xu ly", "kiem chung", "chuyen ngang", "sang ten", "dispute", "transfer",
                "reassign", "resolve", "verification")) yield return PlateDispute;
        if (Has(text, "ho tro", "support", "help desk", "helpdesk") &&
            Has(text, "nguoi truc", "ngoi truc", "truc lien tuc", "truc suot", "tuc thi", "tra loi ngay", "real time",
                "real person", "live chat", "always staffed", "staffed", "immediately", "instant reply", "round the clock"))
            yield return SiteSupport;
        if (facility && Has(text, "cao hon gia", "cao hon muc", "thu du", "tinh du", "tinh sai", "thu sai",
                "overcharged", "overcharge", "charged extra", "higher than", "more than the posted") && refund)
            yield return IncorrectCharge;
    }
}
