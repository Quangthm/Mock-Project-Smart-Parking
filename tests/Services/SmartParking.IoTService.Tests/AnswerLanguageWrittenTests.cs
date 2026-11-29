using SmartParking.IoTService.Application.Assistant.Guest;

namespace SmartParking.IoTService.Tests;

// SPARK-273 TJ Mục 3: the language a question or a reply is written in, for the llm path.
public sealed class AnswerLanguageWrittenTests
{
    [Theory]
    // English questions, also with Vietnamese-looking proper names.
    [InlineData("Where can I see my upcoming reservations?", "en")]
    [InlineData("How much do I get back if I cancel 40 minutes before the start?", "en")]
    [InlineData("Is there a fee if I park near Đà Nẵng airport for an hour?", "en")]
    // Vietnamese with marks.
    [InlineData("Tôi muốn xem lịch đặt sắp tới ở đâu?", "vi")]
    // Vietnamese without marks.
    [InlineData("huy truoc 20 phut thi duoc hoan bao nhieu", "vi")]
    [InlineData("minh muon xem lich dat cho o dau vay", "vi")]
    // Vietnamese with English screen labels: still Vietnamese.
    [InlineData("Booking → Current booking nằm ở đâu?", "vi")]
    [InlineData("Mo Payment history de xem tien hoan duoc khong", "vi")]
    [InlineData("Gate Check-Out và Parking History khác nhau thế nào?", "vi")]
    // Unmarked Vietnamese place names in an English question are names, not Vietnamese (review R3).
    [InlineData("Parking near Da Nang airport?", "en")]
    [InlineData("Parking near Ho Chi Minh City airport?", "en")]
    [InlineData("Parking near Hoan Kiem lake", "en")]
    // Words shared by both languages do not flip short Vietnamese questions.
    [InlineData("xe may", "vi")]
    [InlineData("them xe may the nao", "vi")]
    [InlineData("bien so xe may o dau", "vi")]
    public void TheWrittenLanguageIgnoresScreenLabels(string text, string expected) =>
        Assert.Equal(expected, AnswerLanguage.DetectWritten(text));

    [Theory]
    [InlineData("Current booking")]
    [InlineData("My Vehicles o dau")]
    [InlineData("Payment history")]
    [InlineData("OK")]
    [InlineData("12:30")]
    public void LabelsAndShortTokensHaveNoLanguage(string text) => Assert.Null(AnswerLanguage.DetectWritten(text));

    [Theory]
    [InlineData("Bạn mở Booking → Current booking để xem điều khoản của lịch đặt.", "en", true)]
    [InlineData("Open Booking → Current booking to review the terms of the reservation.", "vi", true)]
    [InlineData("Open Booking → Current booking to review the terms of the reservation.", "en", false)]
    [InlineData("Bạn mở Booking → Current booking để xem điều khoản của lịch đặt.", "vi", false)]
    // An English reply that quotes a Vietnamese article title stays English.
    [InlineData("The article \"Hủy đặt chỗ\" explains that a cancellation 30 minutes or more before the start gets a 100% refund.", "en", false)]
    // A quoted Vietnamese title in an English reply is not the reply's language.
    [InlineData("See \"Hướng dẫn đặt chỗ và thanh toán\" in Booking.", "en", false)]
    // A Vietnamese reply listing English labels stays Vietnamese.
    [InlineData("Vào Parking Operations → Gate Check-Out hoặc Parking History với bộ lọc Status.", "vi", false)]
    public void AReplyInTheOtherLanguageIsDetected(string reply, string expected, bool other) =>
        Assert.Equal(other, AnswerLanguage.WrittenInOther(reply, expected));
}
