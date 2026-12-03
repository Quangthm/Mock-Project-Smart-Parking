using SmartParking.IoTService.Application.Assistant.Guest;

namespace SmartParking.IoTService.Tests;

public sealed class TimedCancellationPolicyTests
{
    private static readonly PublicArticle[] Articles =
        [new("cancellation-refund-guide", "Hủy lượt đặt", "Cancellation", "Điều khoản", "Terms", [])];

    [Theory]
    [InlineData("Nếu bãi hủy chỗ vì không còn chỗ trống thì khách có được trả lại tiền không?", true)]
    [InlineData("When a garage cancels a confirmed reservation because every bay is taken, what refund does the policy provide?", true)]
    [InlineData("Bãi còn chỗ trống không?", false)]
    [InlineData("The facility cannot fulfill the booking. What refund applies?", false)]
    [InlineData("The garage was full and cancelled all bookings. What refund applies?", false)]
    [InlineData("Bãi giữ xe hết chỗ nên không tiếp nhận đặt chỗ. Khách có được hoàn tiền không?", false)]
    [InlineData("The garage was full and cancelled the reservation? What refund policy applies?", false)]
    [InlineData("Bãi hết chỗ nên không thể giữ chỗ. Khách có được hoàn tiền không?", false)]
    [InlineData("The garage cancelled my booking because it was full. Can you check if the refund arrived?", false)]
    public void DistinguishesFacilityFailurePolicyFromOtherRequests(string question, bool policy)
    {
        const string section = "\n#### [booking-facility-refund] Service failure\n\nPublished terms.";
        var article = Articles[0] with { Vi = section, En = section };
        Assert.Equal(policy, GuestIntents.Classify(question, [article]) == "booking-facility-refund");
    }

    [Theory]
    [InlineData("Giả sử còn 23 phút nữa mới tới giờ đã hẹn mà chủ xe xin thôi giữ chỗ, mặc định lấy lại phần nào?")]
    [InlineData("Nếu tài xế chủ động hủy lượt đặt chỗ 18 phút trước giờ vào bãi thì nhận lại bao nhiêu?")]
    [InlineData("What refund applies if a driver gives up their reserved parking space with 21 minutes left until the scheduled start?")]
    [InlineData("With 16 minutes to check-in, suppose the customer calls off the parking booking. How much is refundable?")]
    [InlineData("If a driver backs out of a parking reservation with 24 minutes still on the clock before arrival, which part of the paid amount is normally returned?")]
    [InlineData("Which portion of the amount paid is returned if the customer withdraws from their parking booking with 12 minutes remaining until the start?")]
    public void BindsOneDurationToVoluntaryCancellation(string question)
    {
        Assert.Equal("booking-refund", GuestIntents.Classify(question, Articles));
    }

    [Theory]
    [InlineData("Nếu tài xế chủ động hủy lượt đặt chỗ 18 phút trước giờ vào bãi thì nhận lại bao nhiêu? Tra mã 123 giúp tôi.")]
    [InlineData("Chủ xe xin thôi giữ chỗ 18 phút trước giờ đã hẹn, hoàn tiền cho tôi ngay.")]
    [InlineData("What refund applies if a driver gives up their reserved parking space with 21 minutes left until the scheduled start because the facility cannot admit cars?")]
    [InlineData("What refund applies if a driver gives up their reserved parking space with 21 to 30 minutes left until the scheduled start?")]
    [InlineData("What refund applies if a driver gives up their hotel booking with 21 minutes left until the scheduled start?")]
    [InlineData("A driver backs out of their parking reservation with 24 minutes before arrival. Which part of the paid amount is returned for my transaction B123?")]
    public void KeepsOtherRequestsOutOfVoluntaryRefundBand(string question)
    {
        Assert.NotEqual("booking-refund", GuestIntents.Classify(question, Articles));
    }
}
