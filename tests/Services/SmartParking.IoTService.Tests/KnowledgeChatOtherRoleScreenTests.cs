using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using SmartParking.IoTService.Application.Assistant.Guest;
using static SmartParking.IoTService.Tests.KnowledgeChatPipelineHost;

namespace SmartParking.IoTService.Tests;

// SPARK-273 TK Mục 1b: a screen of another role that the role's Navigation names (Owner price screens for Admin,
// Driver account screens for personal parking) must not be presented as the user's own. Synthetic replies, written
// for this check; none comes from a holdout set.
public sealed class KnowledgeChatOtherRoleScreenTests
{
    private static readonly Type Resources = typeof(GuestHandlers).Assembly
        .GetType("SmartParking.IoTService.Application.Assistant.Navigation.AssistantPromptResources", throwOnError: true)!;
    private static readonly Func<string, string, string?> OtherRoleScreen = Resources
        .GetMethod("OtherRoleScreen", BindingFlags.Static | BindingFlags.NonPublic)!
        .CreateDelegate<Func<string, string, string?>>();
    private static readonly Func<string, string?> LabelRole = Resources
        .GetMethod("LabelRole", BindingFlags.Static | BindingFlags.NonPublic)!
        .CreateDelegate<Func<string, string?>>();
    private static readonly Func<string, string> Navigation = Resources
        .GetMethod("Navigation", BindingFlags.Static | BindingFlags.NonPublic)!
        .CreateDelegate<Func<string, string>>();
    private static readonly string Instructions =
        (string)Resources.GetProperty("Instructions", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;

    [Theory]
    [InlineData("admin", "You can update a lot's hourly rate in Business → Policies → Policy Settings, then Edit Policy.", "Policy Settings")]
    [InlineData("admin", "Bạn mở Edit Policy rồi sửa ở mục Pricing and Deposit.", "Edit Policy")]
    [InlineData("owner", "Bạn xem hóa đơn của lượt gửi xe ở Booking → Payment history.", "Payment history")]
    [InlineData("operator", "Open Booking → Booking history to see that invoice.", "Booking history")]
    [InlineData("admin", "Check Booking → Current booking for the terms.", "Current booking")]
    [InlineData("owner", "Bạn đặt chỗ ở Search Parking.", "Search Parking")]
    [InlineData("admin", "Open Search Parking to book a spot.", "Search Parking")]
    // A role word that is only part of a label does not name the Driver account.
    [InlineData("operator", "Xử lý ở Driver Support Tickets, rồi kiểm Booking → Payment history.", "Payment history")]
    public void AnotherRolesScreenPresentedAsTheUsersOwnIsFlagged(string role, string reply, string label) =>
        Assert.Equal(label, OtherRoleScreen(role, reply));

    [Theory]
    [InlineData("admin", "Admin cannot edit lot prices; the Owner edits them in Business → Policies → Policy Settings, Edit Policy, Pricing and Deposit.")]
    [InlineData("admin", "Giá bãi do chủ bãi sửa ở Policy Settings, mục Pricing and Deposit.")]
    [InlineData("owner", "Tiền hoàn của lượt gửi xe cá nhân xem bằng tài khoản Driver ở Booking → Payment history.")]
    [InlineData("operator", "For your own parking, sign in with your Driver account. Open Booking → Booking history for the invoice.")]
    [InlineData("admin", "Use a separate driver account and open Booking → Current booking to review the terms.")]
    // Review R1: other ways of naming the Driver account or the Owner.
    [InlineData("owner", "Dùng tài khoản lái xe của bạn, mở Booking → Payment history.")]
    [InlineData("operator", "Hướng dẫn khách mở Booking → Current booking trong tài khoản của họ.")]
    [InlineData("admin", "Doanh nghiệp (đối tác) sửa giá ở Policy Settings.")]
    [InlineData("owner", "Tien hoan ca nhan xem bang tai khoan Driver o Booking → Payment history.")]
    [InlineData("operator", "Người lái xem lịch ở Booking → Current booking trong tài khoản của họ.")]
    // Own-role screens and replies without a marked label.
    [InlineData("owner", "Đổi giá ở Business → Policies → Policy Settings, chọn Edit Policy.")]
    [InlineData("operator", "Check the session in Parking Operations → Gate Check-Out.")]
    [InlineData("admin", "Open System → AI Chatbot and use the System chatbot switch.")]
    public void NamedRolesAndOwnScreensAreKept(string role, string reply) =>
        Assert.Null(OtherRoleScreen(role, reply));

    [Theory]
    [InlineData("driver", "Open Booking → Payment history.")]
    [InlineData("guest", "Open Booking → Payment history.")]
    public void DriverAndGuestAreNotChecked(string role, string reply) =>
        Assert.Null(OtherRoleScreen(role, reply));

    [Fact]
    public void LabelsCarryTheirRoleAndUnmarkedLabelsHaveNone()
    {
        Assert.Equal("owner", LabelRole("Policy Settings"));
        Assert.Equal("driver", LabelRole("Payment history"));
        Assert.Null(LabelRole("Gate Check-Out"));
        Assert.Null(LabelRole("Find parking"));
    }

    [Fact]
    public void NavigationAndPromptStateScreenFunctionsAndRoleOwnership()
    {
        var common = Navigation("driver");
        Assert.Contains("Mỗi màn hình chỉ làm được những việc ghi ở dòng của nó", common);
        Assert.Contains("không nói người đang hỏi sửa hay xem được ở đó", common);
        var admin = Navigation("admin");
        Assert.Contains("Sửa giá bãi là việc của Owner, làm trong tài khoản Owner (không có trong menu Admin)", admin);
        Assert.Contains("không nói Admin hay người hỏi sửa được", admin);
        Assert.Contains("Say the user can do or see something on a screen only when their role's Navigation lists that screen with that function",
            Instructions);
        foreach (var role in new[] { "guest", "driver", "owner", "operator", "admin" })
            Assert.DoesNotContain("(owner)", Navigation(role));
    }

    [Fact]
    public async Task AnAdminToldTheyCanEditPricesGetsOneRewrite()
    {
        var bodies = new ConcurrentQueue<string>();
        var logs = new FaqTraceLogs();
        const string first = "You can change the hourly price in Business → Policies → Policy Settings: choose Edit Policy, then Pricing and Deposit.";
        const string second = "Admin cannot edit lot prices; the Owner changes them in Business → Policies → Policy Settings, Edit Policy, Pricing and Deposit.";
        await using var host = await Start("admin", Provider(bodies, first, second), logs: logs);

        var answer = await Ask(host, "How do I change a lot's hourly price?");

        Assert.Equal(2, bodies.Count);
        Assert.Equal(second, answer.GetProperty("content").GetString());
        Assert.Contains("Policy Settings, a screen of the Owner account", bodies.Last());
        var line = Assert.Single(logs.Lines);
        Assert.Contains("RepairTrigger: other_role", line);
        Assert.Contains("Repair: accepted", line);
    }

    [Fact]
    public async Task AnOwnerStillSentToADriverScreenAsTheirOwnFallsBack()
    {
        var bodies = new ConcurrentQueue<string>();
        var logs = new FaqTraceLogs();
        const string reply = "Bạn xem tiền hoàn ở Booking → Payment history.";
        await using var host = await Start("owner", Provider(bodies, reply, reply), logs: logs);

        var answer = await Ask(host, "Tiền hoàn của tôi xem ở đâu?");

        Assert.Equal(2, bodies.Count);
        Assert.NotEqual("ai", answer.GetProperty("mode").GetString());
        Assert.Contains("FallbackReason: other_role", Assert.Single(logs.Lines));
    }

    [Fact]
    public async Task AnOperatorsOwnParkingThroughTheDriverAccountIsDeliveredAtOnce()
    {
        var bodies = new ConcurrentQueue<string>();
        var logs = new FaqTraceLogs();
        const string reply = "Với việc gửi xe của riêng bạn, dùng tài khoản Driver riêng và mở Booking → Payment history.";
        await using var host = await Start("operator", Provider(bodies, reply), logs: logs);

        var answer = await Data(await host.PostGuest("Hóa đơn gửi xe cá nhân của tôi xem ở đâu?"));

        Assert.Single(bodies);
        Assert.Equal(reply, answer.GetProperty("content").GetString());
        Assert.Contains("RepairTrigger: none", Assert.Single(logs.Lines));
    }

    // Review R1: an Operator's operational work sent to a Driver screen keeps the driver_route rewrite (checked first),
    // whose feedback points to the Operator workspace rather than the Driver account.
    [Fact]
    public async Task AnOperatorFeeQuestionSentToADriverScreenKeepsTheDriverRouteRewrite()
    {
        var bodies = new ConcurrentQueue<string>();
        var logs = new FaqTraceLogs();
        const string first = "Kiểm khoản thu ở Gate Check-Out; nếu cần, xem Booking → Payment history.";
        const string second = "Kiểm khoản thu ở Parking Operations → Gate Check-Out hoặc Parking History.";
        await using var host = await Start("operator", Provider(bodies, first, second), logs: logs);

        var answer = await Data(await host.PostGuest("Khoản thu ở cổng vừa rồi chưa rõ đã nhận, nhân viên kiểm ở đâu?"));

        Assert.Equal(2, bodies.Count);
        Assert.Equal(second, answer.GetProperty("content").GetString());
        Assert.Contains("Operator workspace", bodies.Last());
        var line = Assert.Single(logs.Lines);
        Assert.Contains("RepairTrigger: driver_route", line);
        Assert.Contains("Repair: accepted", line);
    }

    private static async Task<JsonElement> Ask(KnowledgeChatPipelineHost host, string question)
    {
        var conversation = await host.OpenConversation();
        var result = await Data(await host.PostChat(conversation, question, 0));
        Assert.Equal("completed", result.GetProperty("state").GetString());
        return result.GetProperty("answer");
    }

    // Each call returns the next scripted reply; the last one repeats.
    private static KnowledgeChatProviderTransport Provider(ConcurrentQueue<string> bodies, params string[] replies) => new(async (request, ct) =>
    {
        bodies.Enqueue(await request.Content!.ReadAsStringAsync(ct));
        var reply = replies[Math.Min(bodies.Count, replies.Length) - 1];
        var text = JsonSerializer.Serialize(new { kind = "answer", reply, sourceIds = new[] { "payment-guide" } });
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new
            {
                candidates = new[] { new { finishReason = "STOP", content = new { role = "model", parts = new[] { new { text } } } } }
            })
        };
    });
}
