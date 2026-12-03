using System.Text.RegularExpressions;

namespace SmartParking.IoTService.Application.Assistant.Guest;

internal static partial class FacilityCancellationPolicy
{
    internal static bool Matches(string message)
    {
        var question = PublicWorkflowQuestions.NormalizeWording(message);
        var inquiry = Inquiry().Match(question);
        if (!inquiry.Success) return false;

        // Consume the entire premise: a full garage may cancel an unrelated
        // service, or a customer may cancel a booking while the lot is full.
        var premise = question.Remove(inquiry.Index, inquiry.Length).Trim();
        return EnglishPremise().IsMatch(premise) || VietnamesePremise().IsMatch(premise);
    }

    private const string EnAsk = @"(?:what (?:refund(?: policy| rules?| terms?)? applies|refund (?:rules|terms) apply|refund does (?:the policy provide|the customer get)|is the (?:standard |usual )?refund(?: policy| in (?:that|this) situation)?)|how much (?:is|would be) refunded|how much of the unused (?:service|value) is refundable|what (?:share|part) of the unused value is returned(?: under the rules)?|what happens to the money for an unused reservation|does (?:the (?:customer|driver)|a driver) get (?:a refund|their money back))";
    private const string ViAsk = @"(?:(?:theo (?:chinh sach chung|quy dinh) |quy dinh )?(?:thi )?(?:khach(?: hang)? |tai xe |nguoi dat )?(?:(?:co )?(?:duoc )?(?:hoan(?: lai)?(?: tien)?|tra lai tien|lay lai tien|nhan lai)(?: ca phan gia tri chua dung| phan tien nao)?(?: khong| bao nhieu| the nao| ra sao| theo (?:muc|nguyen tac) nao)?|phan chua dung duoc hoan the nao)|(?:tien (?:da tra|dat cho|khach da tra truoc)|khoan da thanh toan) (?:duoc )?(?:xu ly|hoan lai|hoan) (?:the nao|ra sao|theo muc nao)|chinh sach hoan tien (?:the nao|ra sao)|(?:quy tac|ty le|muc) hoan phan (?:dich vu |gia tri )?chua (?:dung|su dung) (?:la gi|la bao nhieu))";

    [GeneratedRegex(@"\A" + EnAsk + @" (?:if|when) |\A" + ViAsk + @" neu | (?:" + EnAsk + @"|(?:thi )?" + ViAsk + @")\z")]
    private static partial Regex Inquiry();

    private const string EnSite = @"(?:(?:the|a) )?(?:parking (?:lot|facility|garage)|car park|garage|facility|lot)(?: itself)?";
    private const string EnBooking = @"(?:a |the |their |all |a motorist s )?(?:confirmed |paid |prepaid )?(?:parking )?(?:bookings?|reservations?|(?:booked|reserved) (?:space|spot|bay))";
    private const string EnCancel = @"(?:(?:has to |had to |must |has )?(?:cancel(?:s|led|ed)?|turn(?:s|ed)? away|call(?:s|ed)? off) " + EnBooking + ")";
    private const string EnFailure = @"(?:cannot|can t|could not|couldn t|is unable to|was unable to) (?:honou?r|fulfill?|provide|accommodate) " + EnBooking;
    private const string EnCapacity = @"(?:(?:(?:it|the lot|they) )?(?:is|was|has been) (?:full|overbooked|closed for repairs)|it s full|(?:(?:it )?(?:has|had)|there (?:is|was)) no (?:room|spaces?|spots?|bays?)(?: left| for the vehicle)?|(?:every|each) (?:bay|space|spot) (?:was|is) taken|no bays remain|it cannot fit the car in|they have nowhere to park the car)";
    // A generic facility plus a generic booking does not identify parking.
    [GeneratedRegex(@"\A(?=.*\b(?:parking|car park|park the car|room for the vehicle|fit the car in|every bay is taken)\b)(?:(?:if|when|suppose|say) )?(?:the operator of )?" + EnSite +
        @" (?:" + EnCancel + @" (?:because|as|since) " + EnCapacity + "|" + EnCapacity + @" (?:and|so) (?:it )?(?:" + EnCancel + "|" + EnFailure + ")|" + EnFailure +
        @"|cannot provide the service and (?:therefore )?" + EnCancel +
        @"|accepts a (?:parking )?reservation and then cancels it because " + EnCapacity + @")\z")]
    private static partial Regex EnglishPremise();

    private const string ViSite = @"(?:(?:ben |phia )?bai(?: (?:giu|do|gui)(?: xe)?| xe)?|ben giu xe)";
    private const string ViBooking = @"(?:cho(?: do| gui xe)? da dat|(?:luot|lich|don) (?:da dat|dat(?: cho)?|giu cho)|dat cho)(?: da xac nhan| cua khach)?";
    private const string ViCancel = @"(?:(?:da |phai |chu dong |goi dien )?huy (?:cho(?: cua khach)?|" + ViBooking + "))";
    // Declining a new request is different from being unable to deliver a booked space.
    private const string ViDecline = @"khong (?:the )?(?:bo tri|cung cap|giu|sap xep|tiep nhan) (?:duoc )?(?:cho(?: do| gui xe)? da dat|luot da dat|luot dat(?: cho)? da xac nhan)";
    private const string ViCapacity = @"(?:(?:bai )?(?:da |bao )?(?:het (?:cho(?: trong)?|o|vi tri do)|kin (?:cho|xe)|day(?: cho)?|chat kin)|khong con (?:cho|o)(?: trong)?|khong the nhan them xe|moi vi tri deu co xe)(?: de (?:giao cho khach|phuc vu))?";
    [GeneratedRegex(@"\A(?:theo chinh sach )?(?:(?:neu|khi|gia su|vi du) )?(?:chinh )?(?:" + ViSite + @" (?:(?:" + ViDecline + "|" + ViCancel + @") (?:vi|do) " + ViCapacity + @"(?: va danh huy)?|" +
        ViCapacity + @" (?:nen|va) (?:" + ViDecline + @"|(?:da |phai )?huy " + ViBooking + @")|da nhan dat cho ma sau do phai huy vi " + ViCapacity +
        @")|da tra truoc mot cho gan toi noi thi " + ViSite + @" bao phai huy vi " + ViCapacity +
        @"|khach den gui theo lich da dat nhung " + ViSite + " " + ViCapacity + @" nen huy luot do)\z")]
    private static partial Regex VietnamesePremise();
}
