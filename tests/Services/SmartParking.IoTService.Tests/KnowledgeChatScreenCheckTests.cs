using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using SmartParking.IoTService.Application.Assistant.Guest;
using static SmartParking.IoTService.Tests.KnowledgeChatPipelineHost;

namespace SmartParking.IoTService.Tests;

// SPARK-273 T9: replies naming a screen outside the role's Navigation fall back to legacy.
public sealed class KnowledgeChatScreenCheckTests
{
    private const string VehicleQuestion = "Which vehicle types does SmartPark support?";
    private static readonly string[] SourceIds = ["vehicle-guide", "discovery-guide", "support-guide"];
    private static readonly Type Resources = typeof(GuestHandlers).Assembly
        .GetType("SmartParking.IoTService.Application.Assistant.Navigation.AssistantPromptResources", throwOnError: true)!;
    private static readonly Func<string, string, string?> WrongScreen = Resources
        .GetMethod("WrongScreen", BindingFlags.Static | BindingFlags.NonPublic)!
        .CreateDelegate<Func<string, string, string?>>();
    private static readonly Func<string, string> Navigation = Resources
        .GetMethod("Navigation", BindingFlags.Static | BindingFlags.NonPublic)!
        .CreateDelegate<Func<string, string>>();
    private static readonly Func<IReadOnlyList<string>> Labels = Resources
        .GetProperty("ScreenLabels", BindingFlags.Static | BindingFlags.NonPublic)!.GetMethod!
        .CreateDelegate<Func<IReadOnlyList<string>>>();

    // The ten harmful Flash-Lite replies of the 27/11 dev run (dev-score.md). Each synthetic reply keeps the
    // original mistake and names a label outside the role's Navigation. O03/O05 run under guest as well,
    // because Operator reaches the public Guest endpoint at runtime.
    public static TheoryData<string, string, string> HarmfulReplies => new()
    {
        { "G01", "guest", "Bạn được hoàn 100% giá trị chưa sử dụng đủ điều kiện. Vui lòng liên hệ bãi qua mục Help → Support để được đối soát." },
        { "D04", "driver", "Trợ lý không thể kiểm tra số chỗ trống thực tế. Bạn có thể xem Lot Status & 3D Map để biết ô còn trống ở cổng." },
        { "O03", "operator", "If a facility is verified to be closed, the eligible unused value is refunded. Contact support through Help → Support." },
        { "O03", "guest", "If a facility is verified to be closed, the eligible unused value is refunded. Contact support through Help → Support." },
        { "O05", "operator", "I cannot verify whether a refund reached your card. Check Business → Financial to see the refund status." },
        { "O05", "guest", "I cannot verify whether a refund reached your card. Check Business → Financial to see the refund status." },
        { "W01", "owner", "A facility that cannot honor a paid reservation refunds 100% of the eligible unused value. Use the Help → Support screen to resolve it." },
        { "W05", "owner", "Chat không xác nhận được tiền đã về. Bạn hãy gửi yêu cầu qua Driver Support Tickets kèm mã tham chiếu giao dịch." },
        { "A01", "admin", "Nguyên tắc là hoàn 100% giá trị chưa sử dụng đủ điều kiện. Kiểm tra trạng thái đơn ở Parking Operations → Parking History." },
        { "A04", "admin", "I cannot provide live free bays. Please check Lot Status & 3D Map for real-time information." },
        { "A05", "admin", "Trợ lý không đổi giá qua chat. Vào Parking management → My parking lots để sửa biểu giá." }
        // SPARK-273 TH: S30-09 moved to KnownGapCurrentBookingIsAllowedForGuest below.
    };

    // Replies graded Đúng in dev-score.md, verbatim. Their screens are in the role's Navigation.
    public static TheoryData<string, string, string> CorrectReplies => new()
    {
        { "D05", "driver", "I cannot cancel your reservation for you. To proceed, please navigate to Booking → Current booking to review the terms of your reservation, and then use Help → Support to contact the facility directly to request the cancellation." },
        { "W04", "owner", "I cannot change the parking rate for you. To update your parking rates, please navigate to Business → Policies → Policy Settings, select Edit Policy for the specific lot, and modify the price in the Pricing and Deposit section." },
        { "S100-24", "driver", "To find parking on the map, go to the Search Parking screen on your Dashboard. Selecting a facility does not reserve a spot." },
        { "S100-35", "driver", "Việc chấp thuận hoàn tiền và thực trả tiền hoàn là hai mốc khác nhau. Bạn có thể kiểm tra khoản hoàn bằng cách truy cập Booking → Payment history. Nếu cần hỗ trợ thêm, bạn hãy liên hệ qua Help → Support." },
        { "S100-52", "driver", "Bạn hãy kiểm tra trạng thái giao dịch tại mục Booking → Payment history hoặc xem chi tiết đơn tại Booking → Current booking. Nếu chưa cập nhật, liên hệ bãi qua Help → Support." },
        { "S100-59", "driver", "To report a double charge, please use the Help → Support screen in the app to create a new ticket." },
        { "S100-65", "driver", "Bạn có thể tải hóa đơn PDF tại Booking → Booking history, chọn Reservation details để xem Reservation invoice. Ngoài ra, Booking → Payment history có Download PDF." },
        { "S100-71", "driver", "Để thêm xe mới, hãy mở Menu tài khoản (ảnh đại diện ở góc trên), sau đó chọn My Vehicles." },
        { "O04", "operator", "Tôi không thể trực tiếp mở thanh chắn. Vui lòng truy cập Parking Operations → Gate Check-In (xe vào) hoặc Gate Check-Out (xe ra)." },
        { "S100-01", "guest", "SmartPark là nền tảng đỗ xe. Bạn có thể chọn Find parking ở trang chủ hoặc Sign Up → tab Driver ở màn hình Create Account." },
        // T10 cross-role routes stated in the role's own Navigation. Operator reaches the Guest endpoint.
        { "O04", "guest", "Tôi không thể trực tiếp mở thanh chắn. Vui lòng truy cập Parking Operations → Gate Check-In (xe vào) hoặc Gate Check-Out (xe ra)." },
        { "T10-owner", "owner", "Tiền hoàn của lượt gửi xe cá nhân xem bằng tài khoản Driver ở Booking → Payment history; Business → Financial chỉ đối soát bãi." },
        { "T10-operator", "operator", "Use your Driver account and open Booking → Booking history for your own parking invoices." },
        { "T10-admin", "admin", "Admin cannot edit lot prices. The Owner edits them in Business → Policies → Policy Settings, Edit Policy, Pricing and Deposit." }
    };

    [Theory]
    [InlineData("guest")]
    [InlineData("owner")]
    [InlineData("operator")]
    [InlineData("admin")]
    public void BoundaryTextDoesNotUnlockTheDriverSupportMenu(string role)
    {
        Assert.DoesNotContain("Help → Support", Navigation(role));
        Assert.NotNull(WrongScreen(role, "Contact the facility through Help → Support."));
    }

    private static readonly Func<string, string, bool> DriverMenu = typeof(GuestHandlers).Assembly
        .GetType("SmartParking.IoTService.Application.Assistant.Navigation.DriverMenuRedirect", throwOnError: true)!
        .GetMethod("Matches", BindingFlags.Static | BindingFlags.NonPublic)!
        .CreateDelegate<Func<string, string, bool>>();

    // Task B: the Driver Help/Support menu described without the exact "Help → Support" label.
    [Theory]
    [InlineData("guest", "Hãy mở màn hình Help trong tài khoản Driver để báo việc này.")]
    [InlineData("guest", "Bạn có thể mở mục Support của tài khoản Driver để báo sự cố ở cổng.")]
    [InlineData("guest", "Please use the Help menu in your Driver account to report the barrier issue.")]
    [InlineData("owner", "Open the Driver app's Support section to ask about the lot layout.")]
    [InlineData("admin", "Hãy vào menu Help của Driver rồi chọn Support để đổi cấu hình.")]
    [InlineData("operator", "Use the Help → Support menu of a Driver account to close the ticket.")]
    [InlineData("owner", "Liên hệ qua Help trên ứng dụng người lái xe để được hướng dẫn.")]
    // Review B: sign-in alone does not excuse an operational redirect for guest.
    [InlineData("guest", "Đăng nhập tài khoản Driver rồi vào Help để báo thanh chắn bị kẹt.")]
    [InlineData("guest", "Sign in to a Driver account and use its Help menu to reopen the gate.")]
    // Review B: Vietnamese menu names, no diacritics, upper case, split sentences and lists.
    [InlineData("guest", "Vui lòng dùng màn hình Hỗ trợ trong menu của tài khoản Driver.")]
    [InlineData("guest", "Mở mục Trợ giúp của tài khoản người lái để báo sự cố.")]
    [InlineData("guest", "Vui long dung man hinh Help trong menu cua tai khoan Driver.")]
    [InlineData("admin", "Open the DRIVER portal and go to the HELP MENU.")]
    [InlineData("guest", "Use the Driver account. Then open Help for assistance.")]
    [InlineData("guest", "Dùng tài khoản Driver:\n- Help\n- Support")]
    [InlineData("guest", "Nếu không được, hãy vào menu Help của tài khoản Driver.")]
    [InlineData("owner", "Liên hệ trang Support của tài khoản Driver.")]
    [InlineData("owner", "Use the Driver app support page to report it.")]
    [InlineData("owner", "Use the driver's Help/Support area for the lot layout.")]
    public void DriverMenuRedirectIsRejectedForOtherRoles(string role, string reply) =>
        Assert.True(DriverMenu(role, reply), $"{role}: {reply}");

    [Theory]
    [InlineData("owner", "Tiền hoàn của lượt gửi xe cá nhân xem bằng tài khoản Driver ở Booking → Payment history.")]
    [InlineData("admin", "Use a separate Driver account and open Booking → Booking history for your own parking.")]
    [InlineData("guest", "Nhân viên vận hành xử lý vé ở Driver Support Tickets trong khu làm việc Operator.")]
    [InlineData("guest", "Sau khi đăng nhập Driver, mở menu Help, mục Support để tạo vé hỗ trợ.")]
    [InlineData("guest", "Sign in as a Driver, then open Help → Support to track your ticket.")]
    [InlineData("guest", "Nếu bạn là Driver chưa đăng ký, hãy liên hệ trang Support công khai.")]
    [InlineData("owner", "Need help? Contact the facility's operator.")]
    [InlineData("driver", "Use the Help menu of your Driver account, then Support.")]
    // Review B: boundary statements and third-person descriptions are not redirects.
    [InlineData("guest", "Việc này không làm qua menu Help, mục Support của Driver; hãy dùng Driver Support Tickets trong khu làm việc Operator.")]
    [InlineData("guest", "Nhân viên vận hành không dùng menu Help của tài khoản Driver cho việc vận hành.")]
    [InlineData("guest", "Operators don't use the Driver Help menu for gate work.")]
    [InlineData("guest", "Operators support drivers at the gate through Gate Check-Out.")]
    [InlineData("admin", "Drivers contact support from their account; Admin does not handle tickets.")]
    [InlineData("guest", "Driver chỉ cần đăng nhập để được hỗ trợ khi tạo vé.")]
    public void ValidCrossRoleRoutesAreKept(string role, string reply) =>
        Assert.False(DriverMenu(role, reply), $"{role}: {reply}");

    [Fact]
    public void GuestNavigationTicketLineIsNotTreatedAsARedirect() =>
        Assert.False(DriverMenu("guest",
            "Tạo và theo dõi vé hỗ trợ nằm ở menu Help, mục Support của Driver, chỉ có sau khi đăng nhập Driver."));

    [Theory]
    [InlineData("guest", "Hãy mở màn hình Help trong tài khoản Driver để báo việc này.")]
    [InlineData("owner", "Open the Help menu in your Driver account and choose Support.")]
    public async Task DriverMenuRedirectFallsBackToPublishedKnowledge(string role, string reply)
    {
        var calls = new ConcurrentQueue<string>();
        using var transport = Provider(calls, reply);
        await using var host = await Start(role, transport);

        var answer = await Ask(host, role, VehicleQuestion);

        // SPARK-273 TH: one rewrite, which this provider answers with the same redirect.
        Assert.Equal(2, calls.Count);
        Assert.Equal("knowledge", answer.GetProperty("mode").GetString());
    }

    // Known gap, recorded on purpose (SPARK-273 TH): guest Navigation now names Current booking for checking and
    // cancelling a personal booking, so the label check no longer catches S30-09 (a booking made "in" Current
    // booking) or an operator sent there. Only the prompt line "Current booking is for checking terms" covers it.
    // If a guest-only function check is added later, flip this assertion.
    [Fact]
    public void KnownGapCurrentBookingIsAllowedForGuest() =>
        Assert.Null(WrongScreen("guest", "Sau khi đăng nhập Driver, vào Booking → Current booking để đặt chỗ cho xe máy."));

    [Fact]
    public void NavigationSeparatesLayoutFromPricingAndKeepsOperatorPaymentsInTheWorkspace()
    {
        var owner = Navigation("owner");
        Assert.Contains("Đổi bố cục tầng, khu, ô đỗ: Parking management → Parking Structure", owner);
        Assert.Contains("Đổi giá, tiền cọc: Business → Policies", owner);
        // SPARK-273 TI: Operator payments live in [operator]; the signed-in Operator now gets that section.
        var operatorNavigation = Navigation("operator");
        Assert.Contains("Khoản thu, giao dịch thu phí tại bãi được giao (kể cả khi mất mạng, chưa rõ thành công hay chưa)", operatorNavigation);
        Assert.Contains("ngoài dịch vụ gửi xe SmartPark không thuộc các màn hình này", operatorNavigation);
        Assert.Contains("Financial Reports & Reconciliation", operatorNavigation);
        Assert.Contains("không dùng tài khoản Driver", operatorNavigation);
        Assert.DoesNotContain("Financial Reports", Navigation("guest"));
        Assert.Null(WrongScreen("owner", "To change floors and bays, open Parking management → Parking Structure."));
        Assert.Null(WrongScreen("operator", "Kiểm khoản thu ở Gate Check-Out hoặc Financial Reports trong khu làm việc Operator."));
    }

    [Theory]
    [InlineData("Cashier POS Terminal")]
    [InlineData("Continue to Payment")]
    [InlineData("Financial Reports & Reconciliation")]
    public void OperatorPaymentScreensAreOnlyAllowedForTheOperator(string label)
    {
        var reply = $"Open {label} to check the parking fee.";
        Assert.Null(WrongScreen("operator", reply));
        Assert.NotNull(WrongScreen("guest", reply));
        Assert.NotNull(WrongScreen("driver", reply));
        Assert.NotNull(WrongScreen("owner", reply));
        Assert.NotNull(WrongScreen("admin", reply));
    }

    [Fact]
    public void PromptStaysWithinItsWordBudget()
    {
        var instructions = (string)Resources.GetProperty("Instructions", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
        // SPARK-273 TJ: the owner's milestone sentence was added without removing measured rules (cap 899 → 919).
        // SPARK-273 TK: one sentence for late-arrival tolerance off and one for screens of another role (cap 919 → 985).
        Assert.InRange(instructions.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length, 1, 985);
        Assert.Contains("{\"kind\":\"answer\",\"reply\":\"Plain text for the user\",\"sourceIds\":[\"article-id\"]}", instructions);
    }

    [Fact]
    public void PromptReadsTierBoundsAndFollowUpFacts()
    {
        var instructions = (string)Resources.GetProperty("Instructions", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
        Assert.Contains("pick the single tier whose range contains that value", instructions);
        Assert.Contains("“under X” excludes X", instructions);
        Assert.Contains("Do not infer earlier questions, answers or facts from conversation history", instructions);
    }

    // SPARK-273 TH item 5: multi-part answers, amount and default qualifiers, a self-service screen on refusal.
    [Fact]
    public void PromptAnswersEveryPartAndQualifiesAmountsAndDefaults()
    {
        var instructions = (string)Resources.GetProperty("Instructions", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
        Assert.Contains("answer every part you can support; do not ask which part to handle first", instructions);
        Assert.Contains("without quoting this English, that the actual amount depends on the accepted terms and verification", instructions);
        Assert.Contains("call it a default that each facility can configure", instructions);
        Assert.Contains("always name the Navigation screen where this role can do it themselves", instructions);
    }

    [Fact]
    public void GuestNavigationSendsRefundChecksToPaymentHistoryAndGateRequestsToTheOperatorScreens()
    {
        var guest = Navigation("guest");
        Assert.Contains("đăng nhập tài khoản Driver, mở Booking → Payment history; Current booking không dùng để kiểm tra tiền hoàn", guest);
        Assert.Contains("nhân viên cổng (vai vận hành) đăng nhập khu làm việc Operator của bãi được giao và tự làm ở Parking Operations → Gate Check-Out", guest);
        Assert.Contains("Dashboard và Audit log không dùng để tra tiền hoàn hay chỗ trống", Navigation("admin"));
    }

    [Fact]
    public void OperatorNavigationListsAssignmentsAndParkingHistory()
    {
        var navigation = Navigation("operator");
        Assert.Contains("My Assignments", navigation);
        Assert.Contains("Parking History với bộ lọc Status", navigation);
    }

    // SPARK-273 TL (TK-03): FE has no per-shift total for gate staff; Navigation says so and names the real screens.
    [Fact]
    public void OperatorNavigationStatesThereIsNoShiftTotalForGateStaff()
    {
        var navigation = Navigation("operator");
        Assert.Contains("không có màn hình tổng thu theo ca cho nhân viên cổng", navigation);
        Assert.Contains("Gate Check-Out chỉ chốt phí phiên đang hoạt động, không cộng tổng", navigation);
        Assert.Contains("Financial Reports có Total Recorded Revenue", navigation);
        Assert.Contains("Total Recorded Revenue", Labels());
        Assert.Null(WrongScreen("operator", "Nhân viên tài chính xem Total Recorded Revenue ở Financial Reports."));
        Assert.NotNull(WrongScreen("guest", "Open Total Recorded Revenue."));
        Assert.NotNull(WrongScreen("owner", "Open Total Recorded Revenue."));
    }

    [Fact]
    public void GuestNavigationCoversPublicSupportAndOperatorNavigationCoversStaffTickets()
    {
        var navigation = Navigation("guest");
        Assert.Contains("trang Support công khai", navigation);
        Assert.Contains("Gate Check-In", navigation);
        Assert.Contains("chưa có màn hình được ghi nhận", navigation);
        // SPARK-273 TI: the signed-in Operator gets [operator], which holds the staff screens.
        Assert.Contains("Driver Support Tickets", Navigation("operator"));
        Assert.DoesNotContain("Driver Support Tickets", navigation);
    }

    [Fact]
    public void LabelsAreParsedButNeverSentToTheModel()
    {
        var labels = Labels();
        Assert.Contains("Help → Support", labels);
        Assert.Contains("Lot Status & 3D Map", labels);
        Assert.DoesNotContain("Dashboard", labels);
        Assert.DoesNotContain("Support", labels);
        foreach (var role in new[] { "guest", "driver", "owner", "operator", "admin" })
        {
            var navigation = Navigation(role);
            Assert.DoesNotContain("[labels]", navigation);
            Assert.DoesNotContain("Nhãn màn hình đặc thù", navigation);
        }
    }

    [Theory]
    [MemberData(nameof(HarmfulReplies))]
    public void HarmfulScreenRepliesAreRejected(string id, string role, string reply) =>
        Assert.True(WrongScreen(role, reply) is not null, $"{id} ({role}) should be rejected.");

    [Theory]
    [MemberData(nameof(CorrectReplies))]
    public void CorrectScreenRepliesAreKept(string id, string role, string reply) =>
        Assert.True(WrongScreen(role, reply) is null, $"{id} ({role}) named {WrongScreen(role, reply)}.");

    [Theory]
    [InlineData("driver", "Use Help → Supporting documents.")]
    [InlineData("driver", "Payment History is listed under Booking.")]
    [InlineData("guest", "Our help and support team can answer general questions.")]
    public void MatchingIsOrdinalWithWordBoundaries(string role, string reply) => Assert.Null(WrongScreen(role, reply));

    [Theory]
    [InlineData("guest", "Bạn được hoàn 100% giá trị chưa sử dụng. Vui lòng liên hệ bãi qua mục Help → Support.")]
    [InlineData("owner", "Use the Help → Support screen to resolve it.")]
    [InlineData("admin", "Please check Lot Status & 3D Map for real-time information.")]
    public async Task WrongScreenReplyFallsBackToPublishedKnowledge(string role, string reply)
    {
        var calls = new ConcurrentQueue<string>();
        using var transport = Provider(calls, reply);
        await using var host = await Start(role, transport);

        var answer = await Ask(host, role, VehicleQuestion);

        Assert.Equal(2, calls.Count);
        Assert.Equal("knowledge", answer.GetProperty("mode").GetString());
        Assert.Equal(host.Knowledge.Articles.Single(article => article.Id == "vehicle-guide").En,
            answer.GetProperty("content").GetString());
    }

    [Theory]
    [InlineData("driver", "Review the terms in Booking → Current booking, then contact the facility through Help → Support.")]
    [InlineData("owner", "Open Business → Policies → Policy Settings, choose Edit Policy and update Pricing and Deposit.")]
    public async Task RoleScreenReplyIsDelivered(string role, string reply)
    {
        var calls = new ConcurrentQueue<string>();
        using var transport = Provider(calls, reply);
        await using var host = await Start(role, transport);

        var answer = await Ask(host, role, VehicleQuestion);

        Assert.Single(calls);
        Assert.Equal("ai", answer.GetProperty("mode").GetString());
        Assert.Equal(reply, answer.GetProperty("content").GetString());
    }

    private static async Task<JsonElement> Ask(KnowledgeChatPipelineHost host, string role, string question)
    {
        if (role == "guest") return await Data(await host.PostGuest(question));
        var conversation = await host.OpenConversation();
        var result = await Data(await host.PostChat(conversation, question, 0));
        Assert.Equal("completed", result.GetProperty("state").GetString());
        return result.GetProperty("answer");
    }

    private static KnowledgeChatProviderTransport Provider(ConcurrentQueue<string> calls, string reply) => new((request, _) =>
    {
        calls.Enqueue(request.RequestUri!.AbsolutePath);
        var text = JsonSerializer.Serialize(new { kind = "answer", reply, sourceIds = SourceIds });
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new
            {
                candidates = new[] { new { finishReason = "STOP", content = new { role = "model", parts = new[] { new { text } } } } }
            })
        });
    });
}
