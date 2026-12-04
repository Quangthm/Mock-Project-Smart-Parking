using System.Text.RegularExpressions;

namespace SmartParking.IoTService.Application.Assistant.Guest;

internal static partial class PublicFaqIntents
{
    private const string ViDigit = "(?:mot|hai|ba|bon|nam|sau|bay|tam|chin)";
    private const string ViTimeNumber = @"(?:[0-9]{1,3}|" + ViDigit + @"|(?:" + ViDigit +
        @" )?muoi(?: (?:" + ViDigit + @"|tu|lam))?)";
    private const string ViLeadTime = @"truoc " + ViTimeNumber + @" (?:phut|gio|tieng)";
    private const string ViFacilityCancellation = @"huy (?:luot dat|dat cho|cho do xe)(?: " + ViLeadTime + ")?";
    private const string ViFacilityFailure = @"khong (?:the cung cap|cung cap duoc) dich vu";

    // These whole-question forms describe one public scenario even when its premise and question span two sentences.
    internal static string? MatchRefundScenario(string message, string question, IReadOnlyList<PublicArticle>? articles)
    {
        if (message.Length > 240 || !PublicQuestionCharacters().IsMatch(message.Trim()) ||
            GuestIntents.ContainsExplicitSecrets(message, $" {question} ")) return null;
        if (message.TrimEnd(' ', '?', '!', '.').Contains('?')) return null;
        var article = articles?.FirstOrDefault(a => a.Id == Refund.ArticleId);
        if (article is null) return null;
        if (CancelledBookingWithoutCause().IsMatch(question) || DisputedCancellation().IsMatch(question))
            return "booking-refund-cause";
        if (VoluntaryLeadTimeQuestion().IsMatch(question) || IsTimedCancellationPolicy(question) ||
            ExactCancellationSeconds(message, question) is not null) return Refund.Id;
        // Bind the party cancelling to the reservation. A duration on its own cannot determine the refund reason.
        var scenario = RefundQuestionFrame().Replace(question, " ").Trim();
        if (scenario != question && VoluntaryReservation().IsMatch(scenario)) return Refund.Id;
        if (!(scenario != question && FailedFacilityReservation().IsMatch(scenario)) &&
            !FacilityRefundQuestion().IsMatch(question) && !FacilityCancellationPolicy.Matches(message)) return null;
        return PublishedFaqPassages.Select(FacilityRefund.Id, article, false) is not null &&
            PublishedFaqPassages.Select(FacilityRefund.Id, article, true) is not null
            ? FacilityRefund.Id : "refund-scope-clarification";
    }

    // Consume the entire scenario. Each clause can move, but an identifier, a second
    // instruction, or a different reason for cancellation cannot disappear as filler.
    private static bool IsTimedCancellationPolicy(string question)
    {
        var parts = PolicyLeadTime().Replace(question, " @time ");
        parts = CustomerCancellation().Replace(parts, " @cancel ");
        parts = RefundInquiry().Replace(parts, " @refund ");
        parts = PolicyConnectors().Replace(parts, " ");
        var clauses = parts.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return clauses is ["@time", "@cancel", "@refund"] or ["@cancel", "@time", "@refund"]
            or ["@refund", "@cancel", "@time"];
    }

    // Replace the whole measurement with a grammatical placeholder for classification.
    // Only return its true value when the remaining question binds all three clauses.
    internal static int? ExactCancellationSeconds(string message, string question)
    {
        if (!PublicQuestionCharacters().IsMatch(message.Trim()) || SignedOrDecimal().IsMatch(message)) return null;
        var measures = Measurement().Matches(question);
        if (measures.Count != 1) return null;
        var measure = measures[0];
        var seconds = measure.Groups["quarter"].Success ? 900 : measure.Groups["half"].Success ? 1800 :
            measure.Groups["threeQuarters"].Success ? 2700 : 0;
        var previousUnit = int.MaxValue;
        foreach (Match component in DurationComponent().Matches(measure.Value))
        {
            var unit = component.Groups["h"].Success ? 3600 : component.Groups["m"].Success ? 60 : 1;
            if (unit >= previousUnit) return null;
            previousUnit = unit;
            seconds += int.Parse(component.Groups["n"].Value) * unit;
        }
        var placeholder = AnswerLanguage.Detect(message) == "en" ? "2 minutes" : "2 phut";
        var frame = question.Remove(measure.Index, measure.Length).Insert(measure.Index, placeholder);
        foreach (var clause in message.Split(',', StringSplitOptions.RemoveEmptyEntries).Skip(1))
        {
            var next = PublicFaqRetrieval.Normalize(clause);
            if (PolicyLeadTime().Match(next) is { Success: true, Index: 0 } lead &&
                RefundInquiry().IsMatch(next[(lead.Index + lead.Length)..])) return null;
        }
        var scenario = RefundQuestionFrame().Replace(frame, " ").Trim();
        return IsTimedCancellationPolicy(frame) || VoluntaryLeadTimeQuestion().IsMatch(frame) ||
            RefundTimingQuestion().IsMatch(frame) || ShortRefundTimingQuestion().IsMatch(frame) ||
            scenario != frame && VoluntaryReservation().IsMatch(scenario)
            ? seconds : null;
    }

    private const string Component = @"(?<n>[0-9]{1,4}) (?:(?<h>hours?|hrs?|gio|tieng)|(?<m>minutes?|mins?|phut)|seconds?|secs?|giay)\b";

    [GeneratedRegex(@"\b(?:exactly )?(?:(?<quarter>(?:a|one) quarter of an hour)|(?<half>half an hour|nua (?:gio|tieng))|(?<threeQuarters>three quarters of an hour)|" + Component + @"(?:(?: (?:and|va))? " + Component + @"){0,2})\b")]
    private static partial Regex Measurement();

    [GeneratedRegex(Component)]
    private static partial Regex DurationComponent();

    [GeneratedRegex(@"(?:[+−-]\s*[0-9]|[.,]\s*[0-9]|[0-9]\s*[-.,:/])")]
    private static partial Regex SignedOrDecimal();

    private const string StartVi = @"(?:gio|luc|khung)(?: gio)? (?:vao(?: bai)?|bat dau|den|da hen|hen)";
    private const string StartEn = @"(?:the |its |their )?(?:booked |reserved |scheduled )?(?:(?:(?:parking )?(?:reservation|booking|slot)|it) (?:starts|begins)|start(?: time)?|arrival(?: time)?|check in)";

    [GeneratedRegex(@"\b(?:con (?:dung )?(?<minutes>[0-9]{1,3}) phut(?: nua)? (?:moi (?:toi|den)|la (?:toi|den)) " + StartVi +
        @"|(?:truoc " + StartVi + @" (?<minutes>[0-9]{1,3}) phut|(?<minutes>[0-9]{1,3}) phut truoc " + StartVi +
        @"|truoc (?<minutes>[0-9]{1,3}) phut)|(?:with )?(?<minutes>[0-9]{1,3}) (?:minutes?|mins?)(?: (?:still )?(?:left|remaining|on the clock))? (?:before|until|to) " + StartEn + @")\b")]
    internal static partial Regex PolicyLeadTime();

    [GeneratedRegex(@"\b(?:nguoi dat cho do xe (?:chu dong |tu )?huy|(?:khach(?: hang)?|chu xe|tai xe|nguoi lai)(?: tu nguyen| tu| xin| chu dong| muon)? " +
        @"(?:huy|bo|thoi|ngung)(?: luot| viec)? (?:giu cho|dat cho(?: (?:do|gui) xe)?|cho do(?: xe)?|suat gui xe)|" +
        @"(?:(?:a|the) (?:customer|driver)|someone)(?: voluntarily| chooses to| decides to)? " +
        @"(?:cancels?|calls? off|gives? up|backs? out of|withdraws? from) (?:a|the|their) (?:parking (?:booking|reservation|spot)|reserved parking space))\b")]
    private static partial Regex CustomerCancellation();

    [GeneratedRegex(@"\b(?:(?:duoc )?(?:hoan(?: lai)?|tra lai|lay lai|nhan lai)(?: tien)? (?:bao nhieu(?: phan tram)?|phan nao|the nao)|" +
        @"(?:muc|ty le) hoan(?: mac dinh)? (?:la )?(?:bao nhieu|may phan tram)|ty le tra lai tien la may phan tram|" +
        @"what refund rate (?:ordinarily|normally|usually) applies|" +
        @"(?:how much|(?:what|which) (?:share|portion|percentage|part))(?: of (?:the )?(?:payment|paid amount|amount paid))? (?:is (?:normally |usually )?(?:refund(?:ed|able)|returned|paid back)|(?:do|does) (?:they|the driver|the customer) get back)|" +
        @"what refund (?:applies|is due))\b")]
    private static partial Regex RefundInquiry();

    [GeneratedRegex(@"\b(?:neu|gia su|vi du|thi|ma|khi|luc|mac dinh|thong thuong|cho hoi|trong quy tac chung|theo (?:chinh sach chung|quy dinh)|if|suppose|say|when|normally|by default)\b")]
    private static partial Regex PolicyConnectors();

    internal static bool NeedsRefundScope(string question)
    {
        var text = $" {question} ";
        if (Has(text, "muon huy", "tu huy", "bo giua chung", "cancel", "cancelling") &&
            Has(text, "nhan lai tien", "lay lai tien", "tien tra lai", "money back", "get refunded") &&
            !Has(text, "dat cho", "giu cho", "cho do", "booking", "reservation", "goi", "pass", "ve thang", "ve nam"))
            return true;
        var mentionsCause = Has(text, "facility cancels", "lot cancels", "garage cancels", "cancelled by the facility",
                "canceled by the facility", "cannot provide service", "cannot provide the service",
                "bai huy", "bai do huy", "bai do xe huy", "khong the cung cap dich vu", "khong cung cap duoc dich vu");
        var qualifiedCancellation = Has(text, "reservation", "booking", "luot dat", "cho do", "dat cho") &&
            Has(text, "cancel", "cancels", "canceled", "cancelled", "huy") &&
            Has(text, "because", "due to", "caused by", "by the", "bi huy", "boi", "vi", "ly do", "nguyen nhan");
        if (UnspecifiedCancellation().IsMatch(question)) return true;
        return (mentionsCause || qualifiedCancellation) &&
            Has(text, "refund", "refunded", "refundable", "money back", "refunds", "hoan", "lay lai tien") &&
            !Has(text, "goi", "pass", "passes", "ve thang", "ve nam");
    }

    [GeneratedRegex(@"\A(?:neu )?bi huy (?:thi )?(?:hoan(?: tien)? (?:sao|the nao|bao nhieu)|co duoc hoan tien khong)\z|" +
        @"\A(?:cho hoi )?(?:vu )?(?:bi )?huy truoc gio (?:co )?(?:lay lai tien|hoan tien)(?: duoc)? khong\z|" +
        @"\A(?:someone|they) (?:called it off|cancelled it|canceled it)(?: shortly before the start)? (?:which|what) refund (?:terms|rules) apply\z")]
    private static partial Regex UnspecifiedCancellation();

    [GeneratedRegex(@"\A(?:(?:neu )?(?:luot dat(?: cho)?|cho (?:do|gui xe) da dat|don dat cho) (?:da )?bi huy (?:thi )?(?:hoan(?: tien)? (?:sao|the nao|bao nhieu)|co duoc hoan tien khong)|(?:if )?(?:a|the) parking (?:booking|reservation) (?:was|is|gets) cancel(?:led|ed) (?:what refund(?: policy)? applies|(?:what|which) refund (?:rules|terms) apply))\z")]
    private static partial Regex CancelledBookingWithoutCause();

    [GeneratedRegex(@"\A(?:the )?(?:parking lot|garage|car park) (?:(?:was|is) full but )?(?:did not|didn t|never) cancel (?:the |a )?(?:parking )?(?:reservation|booking)(?: despite being full)? (?:what refund(?: policy)? applies|how much is refunded)\z")]
    private static partial Regex DisputedCancellation();

    [GeneratedRegex(@"\A(?:neu )?(?:(?:toi|minh) )?huy(?: (?:luot dat|dat cho|lich dat cho|cho do xe))? " +
        ViLeadTime + @"(?: thi)?(?: (?:sao|(?:co )?(?:duoc )?hoan(?: tien)? (?:khong|bao nhieu)))?\z")]
    private static partial Regex VoluntaryLeadTimeQuestion();

    private const string EnReservation = @"(?:a|the|their) parking (?:booking|reservation)";
    private const string EnNumber = @"(?:[0-9]{1,3}|ten|eleven|twelve|thirteen|fourteen|fifteen|sixteen|seventeen|eighteen|nineteen|twenty|thirty)";
    private const string EnTime = @"(?:with )?" + EnNumber + @" minutes? (?:before (?:it starts|the start)|beforehand|early|to spare)";
    private const string ViReservation = @"(?:cho do(?: xe)?|cho gui xe|luot dat(?: xe| cho)?|dat cho)";
    private const string ViBefore = @"truoc (?:(?:gio|luc) (?:bat dau|vao|den|hen) )?" + ViTimeNumber + @" (?:phut|gio|tieng)";

    [GeneratedRegex(@"\A(?:how much (?:is|would be) (?:normally )?refunded|what refund applies) if |" +
        @" (?:what (?:share|portion) (?:of the payment )?(?:is (?:normally )?refundable|qualifies for a refund)|" +
        @"what refund (?:applies|does the customer get)|how much is refunded|(?:thi )?(?:duoc )?hoan(?: tien)? bao nhieu|" +
        @"(?:thi )?co hoan du phan chua su dung khong|tien hoan tinh theo phan nao)\z")]
    private static partial Regex RefundQuestionFrame();

    [GeneratedRegex(@"\A(?:(?:if )?(?:a driver|the driver|the customer|a customer) (?:cancels|calls off) " + EnReservation +
        " " + EnTime + @"|(?:neu )?(?:khach|tai xe) (?:tu (?:nguyen )?)?huy " + ViReservation + " " + ViBefore + @")\z")]
    private static partial Regex VoluntaryReservation();

    [GeneratedRegex(@"\A(?:(?:if )?(?:the facility|the parking lot|a garage|the garage) (?:cancels " + EnReservation +
        "(?: " + EnTime + @")? because it cannot provide (?:the )?service|cannot (?:honour|honor|fulfil|fulfill) " +
        EnReservation + @" and (?:calls it off|cancels it)(?: " + EnTime + @")?)|(?:neu )?bai(?: do xe)? (?:" +
        ViFacilityFailure + @" (?:va|nen) (?:phai )?huy " + ViReservation + @"(?: " + ViBefore + @")?|(?:phai )?huy " +
        ViReservation + @" (?:vi|do) (?:khong phuc vu duoc|" + ViFacilityFailure + @")(?: du chi con " +
        ViTimeNumber + @" phut la toi gio)?))\z")]
    private static partial Regex FailedFacilityReservation();

    [GeneratedRegex(@"\A(?:neu )?bai(?: (?:do xe|gui xe))? (?:" + ViFacilityCancellation + @" (?:vi|do) " +
        ViFacilityFailure + "|" + ViFacilityFailure + @" (?:va|nen) " + ViFacilityCancellation +
        @")(?: thi)? (?:khach|tai xe) (?:se )?(?:duoc )?hoan(?: tien)? (?:the nao|bao nhieu|theo muc nao)\z|" +
        @"\Aif (?:there are [0-9]{1,3} minutes left before the (?:booked )?start of a parking reservation and the (?:facility|parking lot) cancels it|" +
        @"the (?:facility|parking lot) cancels a parking reservation) because it cannot provide (?:the )?service " +
        @"(?:does it refund the customer|what refund does the customer get|how much is refunded|what refund applies)\z")]
    private static partial Regex FacilityRefundQuestion();

    private static PublicFaqRoute? MatchPolicyContext(string text)
    {
        if (Has(text, "bien so", "license plate", "phone number",
            "ma xac minh", "ma dat cho", "booking reference", "reservation id", "so dien thoai") ||
            !HasOnlyPolicyNumbers(text)) return null;

        var parking = Has(text, "parking", "gui xe", "do xe", "cho do xe", "bai do", "smartpark", "smartparking") ||
            Has(text, "driver", "tai xe", "nguoi lai") && Has(text, "reservation", "booking", "dat cho");
        var routes = new[]
        {
            Has(text, "advance booking", "booking limit", "book ahead", "ahead of time", "dat truoc", "giu cho") &&
            Has(text, "mac dinh", "toi da", "truoc bao lau", "truoc bao nhieu", "truoc ca tuan", "default", "usual", "limit", "how far") &&
            parking ? Advance : null,
            Has(text, "huy", "bo mot suat", "bo suat", "cancel", "cancels", "cancelling", "canceling", "cancellation", "back out", "drops") &&
            Has(text, "dat cho", "lich dat", "luot dat", "cho do xe", "suat gui xe", "booking", "reservation") &&
            Has(text, "hoan", "refund", "refundable", "refunds") &&
            (Has(text, "truoc", "before") && Has(text, "phut", "gio", "minute", "minutes", "hour", "hours") ||
             Has(text, "chinh sach", "mac dinh", "default", "band", "in general", "what determines")) &&
            parking ? Refund : null,
            Has(text, "nua dem", "0 gio", "0h", "sang ngay moi", "qua ngay moi", "midnight") &&
            Has(text, "mien phi", "free minutes", "free parking", "grace period", "free allowance") &&
            Has(text, "do xe", "gui xe", "phien do", "luot do", "parking", "checkout", "stay") ? Overnight : null
        };
        var matches = routes.OfType<PublicFaqRoute>().Take(2).ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }

    private static bool IsReservationRefundExample(string message, string question)
    {
        var text = $" {question} ";
        if (!RefundExampleCharacters().IsMatch(message.Trim()) ||
            GuestIntents.ContainsExplicitSecrets(message, text) ||
            Has(text, "my", "mine", "cua toi", "cua minh", "tai khoan", "account", "booking reference",
                "pass", "passes", "goi", "ve thang", "ve nam", "cancel for me", "giup", "gui cho", "send me",
                "check", "look up", "kiem tra ho", "ngay bay gio", "right now", "facility failure",
                "sau gio", "after the start", "after it started", "after arrival") ||
            !RefundLeadTime().IsMatch(question) ||
            !Has(text, "truoc", "som", "con", "before", "early", "to spare", "left", "to go")) return false;

        // Specific amounts, timestamps and record numbers are outside this grammar.
        if (NumericToken().Matches(text).Any(n => !TimeQuantity().IsMatch(text.AsSpan(n.Index)))) return false;
        return CancelledParkingReservation().IsMatch(question) &&
            Has(text, "hoan", "tien tra lai", "khoan da thu", "phan tram", "tra lai bao nhieu",
                "refund", "refunds", "refundable", "money back", "money returned", "get back");
    }

    [GeneratedRegex(@"\A[\p{L}\p{M}0-9 ,.:;!?“”’'\-]+\z", RegexOptions.CultureInvariant)]
    private static partial Regex RefundExampleCharacters();

    [GeneratedRegex(@"\b(?:[0-9]{1,3} (?:minutes?|phut)|(?:ten|fifteen|twenty|thirty|forty five) minutes|half an hour|nua (?:gio|tieng))\b")]
    private static partial Regex RefundLeadTime();

    [GeneratedRegex(@"\b(?:(?:huy|bo) (?:mot )?(?:suat gui xe|luot (?:giu cho|dat)(?: cho)? (?:gui xe|do xe)|cho do xe|luot dat truoc gio vao [0-9]{1,3} phut)|(?:cancel(?:s|ling|ing)?|cancelled|canceled|cancellation of) (?:a |the |their |an ordinary )?parking (?:booking|reservation|space)|parking (?:booking|reservation) (?:is |was |gets )?(?:cancelled|canceled))\b")]
    private static partial Regex CancelledParkingReservation();

    private static bool HasOnlyPolicyNumbers(string text)
    {
        var numbers = NumericToken().Matches(text);
        if (numbers.Count == 0) return true;
        if (numbers.Count > 2 || numbers.Any(number => text[number.Index - 1] != ' ' ||
            !TimeQuantity().IsMatch(text.AsSpan(number.Index)))) return false;
        return numbers.Count == 1 || Has(text, "0 gio", "0h") && Has(text, "15 phut");
    }

    private static IEnumerable<PublicFaqRoute> FocusedRoutes(string text)
    {
        var vehicleChange = ChangeVehicleType().IsMatch(text) ||
            Has(text, "instead", "thay bang") && Has(text, "xe may", "o to", "motorbike", "motorcycle") &&
            Has(text, "car", "o to", "loai xe");
        if (vehicleChange &&
            Has(text, "chon", "picked", "selected", "choosing", "picking", "selecting", "booked") &&
            Has(text, "bai", "chon cho", "lot", "facility", "car park", "garage"))
            yield return VehicleChange;
        if (Has(text, "nua dem", "midnight") &&
            Has(text, "mien phi", "free period", "free minutes", "free parking", "free threshold", "grace period"))
            yield return Overnight;
        if (Has(text, "tra hai lan", "tra tien hai lan", "thanh toan hai lan", "bi tru tien hai lan", "tru tien hai lan",
                "hai khoan phi", "hai lan tru tien", "paid twice", "charged twice", "charged me twice", "double charge",
                "double charged", "duplicate payment", "duplicate charge", "two charges") &&
            Has(text, "dat cho", "lich dat", "gui xe", "do xe", "luot do", "booking", "reservation", "parking", "car park"))
            yield return IncorrectCharge;
        if (Has(text, "phi luc ra", "phi ra bai", "phi gui xe", "phi do xe", "bai gui xe", "parking", "booking", "car park", "exit fee") &&
            (Has(text, "phi", "gia", "tien", "charge", "fee", "price") &&
             Has(text, "cao hon gia", "cao hon muc", "nhieu hon muc", "thu sai", "tinh sai", "overcharged", "wrong amount", "higher than")) &&
            Has(text, "phan anh", "khieu nai", "bao", "hoi lai", "report", "dispute", "appeal"))
            yield return IncorrectCharge;
        if ((Has(text, "o do", "cho do", "vi tri do", "o khac", "spot", "bay", "space") &&
            Has(text, "phan o khac", "phan mot o khac", "phan cho khac", "xep cho khac", "doi o do", "doi cho do",
                "assigned spot is different", "assigned a different spot", "given a different bay",
                "allocated a different space", "different from what i picked", "different from the one i chose",
                "change my assigned spot", "swap my assigned space")) ||
            Has(text, "bay i requested", "spot i requested", "o da chon") &&
            Has(text, "occupied", "co xe") && Has(text, "another", "comparable", "alternative", "thay the"))
            yield return Alternative;
        if (Has(text, "lich dat", "dat cho", "bookings", "reservation", "reservations") &&
            Has(text, "khong tai duoc", "khong hien thi", "khong load", "tai mai khong len", "loi tai",
                "not loading", "won t load", "failed to load", "can t load", "unable to load"))
            yield return BookingUnavailable;
        if ((Has(text, "den bai", "vao bai", "parking entrance") ||
             Has(text, "cong vao", "entry gate", "check in") && Has(text, "gui xe", "bai do", "parking", "car park")) &&
            Has(text, "ma qr", "qr code") &&
            Has(text, "khong quet duoc", "khong quet", "quet khong duoc", "won t scan", "cannot scan", "can t scan", "doesn t scan"))
            yield return EntryIssue;
        if (Has(text, "gui xe", "parking", "car park") &&
            Has(text, "thanh chan o loi ra", "cong ra", "exit barrier", "exit gate") &&
            Has(text, "khong nhac", "khong mo", "stays down", "won t open", "does not open"))
            yield return Exit;
        if (Has(text, "gui xe", "do xe", "parking", "car park", "facility") &&
            Has(text, "khong dat truoc", "khong thong qua dat cho", "without a reservation", "without booking", "walk ins") &&
            Has(text, "thang", "ghe bai", "den bai", "show up", "drive in", "walk ins"))
            yield return WalkIn;
        if (Has(text, "goi thang", "goi nam", "monthly parking pass", "yearly parking pass", "monthly pass", "yearly pass") &&
            Has(text, "bai dong", "bai tam dong", "tam dong", "facility closes", "lot closes", "car park closes"))
            yield return PassClosure;
        if (Has(text, "dat cho", "giu cho", "booking", "reservation", "thanh toan", "parking payment") &&
            Has(text, "thu xac nhan", "mail xac nhan", "tin nhan xac nhan", "confirmation email", "confirmation text",
                "confirmation message") &&
            Has(text, "chua thay", "khong nhan", "never arrives", "never got", "not received", "didn t get"))
            yield return Notice;
        if (Has(text, "hoa don", "chung tu", "bien lai", "invoice", "receipt") &&
            Has(text, "gui xe", "do xe", "parking payment", "parking receipt", "parking invoice", "payment for parking") &&
            Has(text, "xem", "tai", "lay", "lay o dau", "vao dau", "open", "view", "get", "access", "obtain", "download"))
            yield return Invoice;
    }

    [GeneratedRegex(@"\b(?:doi|chuyen)(?: tu| qua| sang| lai| chiec| tu loai)? (?:loai xe|xe may|o to)\b|\b(?:switch(?:ed|ing)?|chang(?:e|ed|ing))(?: from| to| my| the| your| from a| to a| from my| to my)? (?:vehicle type|car(?! park\b)|motorcycle|motorbike)\b", RegexOptions.CultureInvariant)]
    private static partial Regex ChangeVehicleType();

    [GeneratedRegex(@"[0-9]+", RegexOptions.CultureInvariant)]
    private static partial Regex NumericToken();

    [GeneratedRegex(@"\A(?:0h|[0-9]{1,3} (?:phut|gio|ngay|minutes?|hours?|days?)|15 free minutes)\b", RegexOptions.CultureInvariant)]
    private static partial Regex TimeQuantity();

    [GeneratedRegex(@"\A(?:(?:gui xe|do xe|gui|do) )?qua (?:nua dem|0 gio) (?:co )?(?:cong lai|tinh lai|bat dau lai) (?:nguong |moc |thoi gian )?(?:15 phut )?mien phi(?: khong)?\z|\A15 phut mien phi co (?:tinh lai|bat dau lai|duoc tinh lai) (?:khi )?qua (?:nua dem|0 gio)(?: khong)?\z|\A(?:does|do) (?:the )?(?:free parking|free period|grace period|15 free minutes|15 minute grace period) (?:reset|restart) at midnight\z", RegexOptions.CultureInvariant)]
    private static partial Regex OvernightNumberQuestion();
}
