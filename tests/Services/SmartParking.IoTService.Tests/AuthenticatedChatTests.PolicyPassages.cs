using SmartParking.IoTService.Application.Assistant.Guest;

namespace SmartParking.IoTService.Tests;

public sealed partial class AuthenticatedChatTests
{
    [Theory]
    [InlineData("Khách hủy chỗ đỗ trước giờ vào 12 phút thì hoàn bao nhiêu?", 3)]
    [InlineData("Khách hủy chỗ đỗ trước giờ vào 13 phút thì hoàn bao nhiêu?", 47)]
    [InlineData("Khách hủy chỗ đỗ trước giờ vào 25 phút thì hoàn bao nhiêu?", 47)]
    [InlineData("Khách hủy chỗ đỗ trước giờ vào 26 phút thì hoàn bao nhiêu?", 96)]
    [InlineData("Nếu khách tự hủy đặt chỗ đỗ xe trước giờ bắt đầu 12 phút 59 giây thì được hoàn bao nhiêu phần trăm?", 3)]
    [InlineData("Nếu khách tự hủy đặt chỗ đỗ xe trước giờ bắt đầu 1560 giây thì được hoàn bao nhiêu phần trăm?", 96)]
    public async Task VoluntaryCancellationUsesTheThresholdsFromTheActivePublication(string question, int expectedRate)
    {
        await using var fixture = await AuthenticatedChatFixture.Create(publicFaq: true);
        const string basis = "Mức hoàn tính trên số tiền đủ điều kiện đã thực thu. Điều khoản của từng đơn quyết định khoản hoàn cụ thể.";
        var body = """
            #### [booking-refund] Khung hoàn tiền

            - t ≥ 26 phút → 96%
            - 13 phút ≤ t < 26 phút → 47%
            - t < 13 phút → 3%

            """ + "\n" + basis;
        fixture.Corpus.Value = new("synthetic-policy", "test-hash", [
            new PublicArticle("cancellation-refund-guide", "Hủy đặt chỗ", "Cancellation", body, body, ["test"])
        ]);
        var result = await fixture.Data(await fixture.Post("/api/assistant/guest/messages",
            new { requestId = Guid.NewGuid(), locale = "vi", message = question }, ""));
        var answer = result.GetProperty("content").GetString()!;
        Assert.Contains($"mức hoàn mặc định là {expectedRate}%.", answer);
        Assert.Contains(basis, answer);
        Assert.DoesNotContain("→", answer);
        Assert.Equal("cancellation-refund-guide", Assert.Single(result.GetProperty("sources").EnumerateArray()).GetProperty("articleId").GetString());
    }

    [Fact]
    public async Task ParkingContextDoesNotTurnAUtilityBillIntoAParkingPayment()
    {
        await using var fixture = await AuthenticatedChatFixture.Create(publicFaq: true);
        fixture.Corpus.Value = await RoutingPublication();
        var result = await fixture.Data(await fixture.Post("/api/assistant/guest/messages", new
        {
            requestId = Guid.NewGuid(), locale = "en",
            message = "I'm parked here while sorting out a utility bill. The electricity provider shows processing but the bank debited me. Should I pay that bill again?"
        }, ""));
        Assert.Empty(result.GetProperty("sources").EnumerateArray());
        Assert.Contains("parking services", result.GetProperty("content").GetString());
    }
}
