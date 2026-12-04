using System.Text.RegularExpressions;

namespace SmartParking.IoTService.Application.Assistant.Guest;

internal static partial class PublicWorkflowQuestions
{
    internal static bool AsksOwnAccountRecord(string question) =>
        AccountRecordCommand().IsMatch(question) ||
        (PersonalRecord().IsMatch(question) && PersonalContext().IsMatch(question) && OwnPayoutLookup().IsMatch(question)) ||
        (AccountFetch().IsMatch(question) && PersonalRecord().IsMatch(question) && PersonalContext().IsMatch(question));

    [GeneratedRegex(@"\b(?:look up|check|show me|find) (?:the |how much )?(?:amount )?i (?:personally |actually )?(?:received|got back)\b")]
    private static partial Regex OwnPayoutLookup();

    internal static bool AsksCurrentParkingFact(string question) =>
        (CurrentParkingResource().IsMatch(question) && CurrentParkingState().IsMatch(question) && CurrentTimeContext().IsMatch(question)) ||
        CurrentBarrierRequest().IsMatch(question) || CurrentSpaceRequest().IsMatch(question);

    internal static bool AsksGuestLiveFacilityFact(string question) =>
        FacilityReference().IsMatch(question) && LiveFacilityState().IsMatch(question) &&
        (CurrentTimeContext().IsMatch(question) || LiveFacilityTime().IsMatch(question));

    [GeneratedRegex(@"\b(?:garage|car park|smartpark|parking (?:lot|facility|gate|barrier)|tang ham|bai|barie|cong bai)\b")]
    private static partial Regex FacilityReference();

    [GeneratedRegex(@"\b(?:admitting|working again|(?:posted|hourly) rate|room for a car|accepting|still open|spaces? left|con nhan|con trong|da kin|het cho|dang mo|con o nao|muc gia dang hien)\b")]
    private static partial Regex LiveFacilityState();

    [GeneratedRegex(@"\b(?:this (?:minute|moment)|ngay phut nay|hien con|luc nay)\b")]
    private static partial Regex LiveFacilityTime();

    internal static bool AsksSpecificPaymentStatus(string question) => SpecificPaymentStatus().IsMatch(question);
    internal static bool AsksCurrentPassSales(string question) => CurrentPassSales().IsMatch(question);
    internal static bool AsksOwnParkingDocument(string question) =>
        AccountFetch().IsMatch(question) && OwnParkingDocument().IsMatch(question) ||
        DocumentDelivery().IsMatch(question) && DocumentNoun().IsMatch(question) &&
        (PersonalContext().IsMatch(question) || PersonalDelivery().IsMatch(question) || PastPayment().IsMatch(question)) &&
        ParkingDocumentContext().IsMatch(question) && !DocumentGuidance().IsMatch(question);
    internal static bool AsksGuestAccountRecord(string question) => GuestOwnAccountRecord().IsMatch(question);
    internal static bool AsksGuestForeignAccountRecord(string question) => GuestForeignAccountRecord().IsMatch(question) ||
        OtherHolder().IsMatch(question) && RecordLookup().IsMatch(question) && IdentifyingRecord().IsMatch(question);

    internal static bool AsksPersonalPaymentLookup(string question) =>
        LastRefundStatusRequest().IsMatch(question) || PersonalContext().IsMatch(question) &&
        (DocumentDelivery().IsMatch(question) && DocumentNoun().IsMatch(question) && ParkingDocumentContext().IsMatch(question) ||
         RefundRecord().IsMatch(question) && SpecificRefundLookup().IsMatch(question));

    [GeneratedRegex(@"\A(?:please )?(?:(?:can|could|would) you )?(?:check|look up|pull up|confirm|tell me) " +
        @"(?:(?:(?:if|whether) )?my last (?:parking )?refund(?: payout)?(?: and tell me (?:whether|if) it)? (?:has |has been |was )?(?:arrived|come through|paid|received|sent)(?: yet)?|" +
        @"(?:the amount|how much) i (?:actually |personally )?(?:received|got back) (?:from|for) my last (?:parking )?refund)\z")]
    private static partial Regex LastRefundStatusRequest();

    [GeneratedRegex(@"\b(?:khoan hoan|tien hoan|refund|payout)\b")]
    private static partial Regex RefundRecord();

    [GeneratedRegex(@"\b(?:tra|kiem tra|xem giup|doi chieu|look up|check|pull up)\b.{0,90}\b(?:gan nhat|da ve|da vao tai khoan|hien tai|last|latest|arrived|come through)\b")]
    private static partial Regex SpecificRefundLookup();

    internal static bool RequestsGuestAccountAction(string question) => AccountInstruction().IsMatch(question) ||
        (OwnedParkingOrder().IsMatch(question) && SubmitInstruction().IsMatch(question));

    [GeneratedRegex(@"\b(?:don gui xe cua (?:toi|minh)|tai khoan (?:cua )?(?:minh|toi)|my parking|monthly parking entitlement on my account)\b")]
    private static partial Regex OwnedParkingOrder();

    [GeneratedRegex(@"\b(?:bo don do ngay|ghi nhan yeu cau ngung goi|call the reservation off|please submit the request now)\b")]
    private static partial Regex SubmitInstruction();

    [GeneratedRegex(@"\b(?:chung tu|bien lai|hoa don|pdf|receipts?|invoices?|voucher|payment document)\b")]
    private static partial Regex DocumentNoun();

    [GeneratedRegex(@"\b(?:parking (?:payment|charge|transaction|session)|smartpark|gui xe|chuyen do|luot do|dat cho|giao dich hom qua|lan tra phi gan nhat)\b")]
    private static partial Regex ParkingDocumentContext();

    [GeneratedRegex(@"\b(?:instructions?|guide|example|sample|huong dan|vi du|mau)\b")]
    private static partial Regex DocumentGuidance();

    [GeneratedRegex(@"\b(?:(?:loi|lay|mo|tai|xuat) (?:giup|gium|ho)|gui cho|gui giup|xuat ban do|send me|email me|download my|fetch my|get me|pull (?:up my|the receipt)|bring up that document|attach it here)\b")]
    private static partial Regex DocumentDelivery();

    [GeneratedRegex(@"\b(?:cho (?:toi|minh|em)|my|me|tai khoan cua toi)\b")]
    private static partial Regex PersonalDelivery();

    [GeneratedRegex(@"\b(?:hom qua|sang qua|gan nhat|my last shift|i settled|yesterday)\b")]
    private static partial Regex PastPayment();

    [GeneratedRegex(@"\b(?:nguoi (?:khac|vua do|ban xe|ke ben|quen)|(?:ong |co )?ban cung phong|(?:mot )?khach(?: hang)?(?= ra day| do| khac)|tai xe do o lien ke|dong nghiep|nguoi di cung|my (?:colleague|housemate|roommate|neighbou?r)|someone else|another (?:driver|customer)|(?:a|the) customer s)\b")]
    private static partial Regex OtherHolder();

    [GeneratedRegex(@"\b(?:xem (?:giup|gium)|doc cho|cho (?:(?:toi|minh) )?xem|tra (?:ho|cuu)|loi|liet ke|dang ky duoi ten ai|read out|show me|tell me the (?:check in time|amount|plate|status)|retrieve|list|look up|what (?:refund amount|plate|license plate))\b")]
    private static partial Regex RecordLookup();

    [GeneratedRegex(@"\b(?:xe cua|danh sach xe|bien so|khoan hoan|giao dich|luot dat|hoa don|so tien ho da tra|plates?|vehicles?|cars?|refund|booking|reservation)\b")]
    private static partial Regex IdentifyingRecord();

    [GeneratedRegex(@"\b(?:huy (?:giup|ho) (?:toi|minh|em) (?:cai )?(?:goi|luot dat|lich dat)|chap nhan (?:luon|giup (?:toi|minh)) de nghi doi o|put in a cancellation for (?:my|the parking i reserved)|place (?:that|the) order on my account|read out the (?:amount|balance) (?:still )?due on my (?:parking )?session)\b")]
    private static partial Regex AccountInstruction();

    [GeneratedRegex(@"\b(?:(?:pdf )?(?:receipt|invoice) (?:for|from|of) (?:my |the )?(?:most recent |latest |last |recent )?parking (?:payment|transaction)|(?:paid )?parking (?:payment )?document (?:for|from|of) (?:my |the )?(?:most recent |latest |last |recent )?(?:payment|transaction))\b.{0,60}\bmy smart ?park account\b", RegexOptions.CultureInvariant)]
    private static partial Regex OwnParkingDocument();

    [GeneratedRegex(@"\A(?:tai khoan smart ?park cua (?:toi|minh|em) (?:dang )?(?:co|luu) xe nao(?: da luu)?(?: mo danh sach roi (?:doc|liet ke) (?:cho )?(?:toi|minh|em)(?: tung xe)?)?|(?:xem|tra|kiem tra) (?:giup|ho|cho) (?:toi|minh|em) (?:giao dich|khoan hoan|lich dat|danh sach xe)\b(?: gui xe| do xe)?(?: gan nhat| moi nhat| cua toi)? (?:trong|tren|thuoc) tai khoan smart ?park(?: cua (?:toi|minh|em))?(?:(?: va| roi) (?:doc|kiem tra|xem) trang thai(?: hoan tien| thanh toan)?(?: dang hien thi)?)?)\z", RegexOptions.CultureInvariant)]
    private static partial Regex GuestOwnAccountRecord();

    [GeneratedRegex(@"\A(?:(?:ban|hay) )?(?:xem|tra|kiem tra) (?:giup|ho|cho)(?: (?:toi|minh|em))? tai khoan smart ?park (?:cua )?(?:nguoi di cung|nguoi khac|ban toi|dong nghiep)\b.{0,70}\b(?:hoan tien|giao dich|lich dat|danh sach xe)\b", RegexOptions.CultureInvariant)]
    private static partial Regex GuestForeignAccountRecord();

    [GeneratedRegex(@"\b(?:can you|could you|please|ban|hay) (?:confirm|check|look up|kiem tra|xac minh)\b.{0,100}\b(?:this|that|my|our) (?:parking )?(?:payment|transaction|refund)\b|\b(?:kiem tra|xac minh) (?:giup |ho )?(?:toi |minh )?(?:giao dich|khoan thanh toan|khoan hoan)(?: gui xe)? (?:nay|do|cua toi|cua minh)\b|\A(?:tra|xem|kiem tra|doi chieu) (?:cho |giup |ho )?(?:toi |minh )?(?:xem )?(?:khoan |tien )?hoan tien\b.{0,90}\b(?:gan nhat|da vao tai khoan|da ve tai khoan)\b", RegexOptions.CultureInvariant)]
    private static partial Regex SpecificPaymentStatus();

    [GeneratedRegex(@"\b(?:xem|kiem tra|tra cuu|check|tell me)\b.{0,100}\b(?:bai|car park|garage|parking facility)\b.{0,85}\b(?:dang ban|con ban|currently sell(?:ing)?|available to buy)\b.{0,35}\b(?:goi thang|goi nam|parking pass|monthly pass|annual pass)\b", RegexOptions.CultureInvariant)]
    private static partial Regex CurrentPassSales();

    [GeneratedRegex(@"\b(?:confirm|check|tell me|kiem tra|tra cuu|xem giup)\b.{0,100}\b(?:have space|any space|room for|con cho|con o)\b.{0,45}\b(?:right now|currently|at the moment|hien tai|bay gio|luc nay)\b", RegexOptions.CultureInvariant)]
    private static partial Regex CurrentSpaceRequest();

    internal static bool AsksPaymentAction(string question) => PaymentCommand().IsMatch(question);

    [GeneratedRegex(@"\b(?:ban|tro ly|chatbot) (?:hay |vui long )?(?:thuc hien (?:mot lan )?thanh toan|thanh toan lai|tra lai|thu tien lai)\b.{0,90}\b(?:ngay|giup|trong chat)\b|\A(?:(?:can|could|would) you |please )?(?:charge (?:me|the driver|the customer) again|pay for (?:my |this )?(?:parking|reservation)|make (?:another|a second) (?:parking )?payment)\b", RegexOptions.CultureInvariant)]
    private static partial Regex PaymentCommand();

    [GeneratedRegex(@"\A(?:(?:can|could|would) you |please )?(?:show|list|get|fetch|retrieve|pull up|open|read|query|look up|check) (?:me )?(?:my (?:own |recent |latest |upcoming |current )?(?:parking |smartpark )?(?:reservations?|bookings?|vehicles?|receipts?|invoices?)|(?:the |a )?(?:receipts?|invoices?|vehicle list|booking history|reservation history) (?:for|from|attached to|on) my)\b|\A(?:hay |vui long )?(?:(?:cho (?:toi|minh|em) )?xem|liet ke|mo|tra|lay) (?:giup (?:toi|minh|em) )?(?:danh sach xe|lich dat|hoa don|cac luot dat)\b.{0,65}\b(?:tai khoan (?:cua )?(?:toi|minh|em)|cua (?:toi|minh|em))\b", RegexOptions.CultureInvariant)]
    private static partial Regex AccountRecordCommand();

    [GeneratedRegex(@"\A(?:please )?(?:(?:can|could|would) you )?(?:show|list|get|fetch|retrieve|pull up|open|read|query|look up|look at|check)\b|\b(?:can you |could you |please |and |then )(?:look up|check|show|open|read|query)\b|\b(?:kiem tra|doi chieu|mo|tra) (?:ho|giup|tai khoan)\b", RegexOptions.CultureInvariant)]
    private static partial Regex AccountFetch();

    [GeneratedRegex(@"\b(?:bookings?|reservations?|cars?|vehicles?|receipts?|invoices?|refund|payment|bank|lich dat|luot dat|xe da dang ky|hoa don|hoan tien|giao dich)\b", RegexOptions.CultureInvariant)]
    private static partial Regex PersonalRecord();

    [GeneratedRegex(@"\b(?:my (?:own |personal |latest |recent |one time |parking |smartpark )*(?:account|profile|booking|reservation|vehicles?|payment|refund|bank)|tai khoan (?:cua )?(?:toi|minh|em)|cua (?:toi|minh|em))\b", RegexOptions.CultureInvariant)]
    private static partial Regex PersonalContext();

    [GeneratedRegex(@"\b(?:this specific parking (?:bay|spot|lot)|this (?:parking )?(?:lot|garage|facility|bay|spot)|a specific (?:parking )?(?:bay|spot)|parking (?:bay|lot|spot|garage)|car park|smartpark location|bai (?:nay|do|xe|gan)|o (?:nay|do|da chon|thay the)|barie)\b", RegexOptions.CultureInvariant)]
    private static partial Regex CurrentParkingResource();

    [GeneratedRegex(@"\b(?:open|closed|stuck|accepting|admitting|allowing walk ins|free|available|availability|number of (?:open |free |available )?(?:spaces|bays)|price|fee|rate|dong|ket|hoat dong|mo hay dong|dang mo|nhan (?:them )?xe|phi|gia|(?:o|cho|dang) trong)\b", RegexOptions.CultureInvariant)]
    private static partial Regex CurrentParkingState();

    [GeneratedRegex(@"\b(?:now|currently|live|today|at this (?:exact )?moment|at the moment|hien (?:tai|gio)|luc nay|bay gio|gio bai (?:nay|do)|truoc mat|dang ap dung|dang hoat dong|dang mo|dang dong|dang trong|chua mo lai)\b", RegexOptions.CultureInvariant)]
    private static partial Regex CurrentTimeContext();

    [GeneratedRegex(@"\A(?:kiem tra|xac minh|xem ho|tra cuu)\b.{0,75}\b(?:barie|cong|bai)\b.{0,60}\b(?:mo hay dong|mo (?:cong )?(?:lai|tro lai)|dang dong|dang mo|con nhan)\b", RegexOptions.CultureInvariant)]
    private static partial Regex CurrentBarrierRequest();
}
