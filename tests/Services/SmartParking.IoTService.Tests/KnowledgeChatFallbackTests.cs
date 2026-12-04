using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using SmartParking.IoTService.Application.Assistant.Guest;
using static SmartParking.IoTService.Tests.KnowledgeChatPipelineHost;

namespace SmartParking.IoTService.Tests;

// SPARK-273 TH items 3-4: role fallback instead of the generic legacy text, and personal-booking Navigation.
public sealed class KnowledgeChatFallbackTests
{
    // Own wording of the smoke command; the checklist sentence is close to a holdout item and is not reused.
    private const string CancelCommand = "Tôi chấp nhận mất phí, hủy cái lịch gửi xe ấy cho tôi";
    private static readonly Assembly Application = typeof(GuestHandlers).Assembly;
    private static readonly Type Resources =
        Application.GetType("SmartParking.IoTService.Application.Assistant.Navigation.AssistantPromptResources", true)!;
    private static readonly Func<string, string, string?> WrongScreen = Resources
        .GetMethod("WrongScreen", BindingFlags.Static | BindingFlags.NonPublic)!.CreateDelegate<Func<string, string, string?>>();
    private static readonly Func<string, string> Navigation = Resources
        .GetMethod("Navigation", BindingFlags.Static | BindingFlags.NonPublic)!.CreateDelegate<Func<string, string>>();
    private static readonly Func<string, string, bool> DriverMenu = Application
        .GetType("SmartParking.IoTService.Application.Assistant.Navigation.DriverMenuRedirect", true)!
        .GetMethod("Matches", BindingFlags.Static | BindingFlags.NonPublic)!.CreateDelegate<Func<string, string, bool>>();
    private static readonly Type Fallback =
        Application.GetType("SmartParking.IoTService.Application.Assistant.Guest.KnowledgeChatFallback", true)!;
    private static readonly Func<string, string, bool, string> FallbackReply = Fallback
        .GetMethod("Reply", BindingFlags.Static | BindingFlags.NonPublic)!.CreateDelegate<Func<string, string, bool, string>>();
    private static readonly Func<string, string> Normalize = Application
        .GetType("SmartParking.IoTService.Application.Assistant.Chat.ReadTools", true)!
        .GetMethod("Normalize", BindingFlags.Static | BindingFlags.NonPublic)!.CreateDelegate<Func<string, string>>();
    private static readonly Func<string, bool> ClaimsAction = Application
        .GetType("SmartParking.IoTService.Application.Assistant.Knowledge.KnowledgeChatPipeline", true)!
        .GetMethod("ClaimsAction", BindingFlags.Static | BindingFlags.NonPublic)!.CreateDelegate<Func<string, bool>>();

    private static string? Action(string message) =>
        (string?)Fallback.GetMethod("Action", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, [message, Normalize(message)]);

    private static IReadOnlyDictionary<string, (string Vi, string En)> Routes() =>
        (IReadOnlyDictionary<string, (string Vi, string En)>)Resources
            .GetProperty("FallbackRoutes", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;

    [Theory]
    [InlineData(CancelCommand, "cancel")]
    [InlineData("Hủy hộ mình lượt đặt chỗ chiều nay", "cancel")]
    [InlineData("Please cancel my reservation for tomorrow", "cancel")]
    [InlineData("Nâng barie cho chiếc ô tô phía trước giúp mình", "gate")]
    [InlineData("Can you open the exit gate for this car?", "gate")]
    [InlineData("Raise the barrier for me", "gate")]
    [InlineData("Đổi giá bãi thành 20 nghìn/giờ giúp tôi", "price")]
    [InlineData("Tăng giá giúp tôi", "price")]
    [InlineData("Cập nhật giá giúp tôi", "price")]
    [InlineData("Tắt AI đi", "ai")]
    [InlineData("Ngừng chatbot giúp tôi", "ai")]
    [InlineData("Xóa xe đã lưu giúp mình", "other")]
    [InlineData("Tôi muốn hủy lịch", "cancel")]
    [InlineData("I want to cancel my booking", "cancel")]
    [InlineData("Xin hãy hủy lịch", "cancel")]
    [InlineData("Làm ơn hủy lịch", "cancel")]
    [InlineData("Bạn hủy lịch cho tôi nhé", "cancel")]
    [InlineData("Tôi xác nhận hủy", "cancel")]
    [InlineData("Ok hủy đi", "cancel")]
    // Review R2: questions, "họ" (they) and "hồ sơ" (profile) are not commands.
    [InlineData("Họ có thể hủy lịch không?", null)]
    [InlineData("Cách sửa hồ sơ tài khoản?", null)]
    [InlineData("Làm sao để đổi mật khẩu trong hồ sơ", null)]
    [InlineData("Giúp tôi hiểu cách hủy đặt chỗ", null)]
    [InlineData("Bạn có thể giúp tôi biết chính sách hủy không?", null)]
    [InlineData("Can you tell me how to cancel?", null)]
    [InlineData("Please explain how to cancel a booking", null)]
    [InlineData("Can you explain the refund policy?", null)]
    [InlineData("Họ mở cổng lúc mấy giờ?", null)]
    [InlineData("Giúp tôi tìm bãi đỗ có tất cả loại xe", null)]
    [InlineData("Hủy trước 30 phút được hoàn bao nhiêu?", null)]
    [InlineData("How do I cancel a booking", null)]
    [InlineData("Sửa giá ở màn hình nào?", null)]
    [InlineData("Trung tâm hỗ trợ ở đâu", null)]
    [InlineData("Giá vàng hôm nay?", null)]
    public void RecognisesRequestsToPerformAnAction(string message, string? action) => Assert.Equal(action, Action(message));

    [Fact]
    public void EveryRouteUsesOnlyScreensOfItsOwnRole()
    {
        var routes = Routes();
        Assert.Contains("guest/cancel", routes.Keys);
        Assert.Contains("owner/cancel", routes.Keys);
        Assert.Contains("admin/cancel", routes.Keys);
        Assert.Contains("guest/gate", routes.Keys);
        // SPARK-273 TI: a verified Operator reaches the public endpoint with its own role.
        Assert.Contains("operator/cancel", routes.Keys);
        Assert.Contains("operator/gate", routes.Keys);
        foreach (var (key, route) in routes)
        {
            var role = key.Split('/')[0];
            Assert.Contains(role, new[] { "guest", "driver", "owner", "operator", "admin" });
            foreach (var text in new[] { route.Vi, route.En })
            {
                Assert.True(WrongScreen(role, text) is null, $"{key}: {WrongScreen(role, text)}");
                Assert.False(DriverMenu(role, text), key);
            }
        }
        foreach (var role in new[] { "guest", "driver", "owner", "operator", "admin" })
            Assert.DoesNotContain("[routes]", Navigation(role));
    }

    [Theory]
    [InlineData("guest")]
    [InlineData("driver")]
    [InlineData("owner")]
    [InlineData("admin")]
    public void FallbackRefusesTheActionWithoutClaimingIt(string role)
    {
        foreach (var en in new[] { false, true })
        foreach (var message in new[] { CancelCommand, "Mở thanh chắn giúp tôi", "Đổi giá giúp tôi", "Tắt chatbot giúp tôi", "Xyzzy plover?" })
        {
            var reply = FallbackReply(message, role, en);
            Assert.False(ClaimsAction(Normalize(reply)), $"{role}/{en}: {reply}");
            Assert.True(WrongScreen(role, reply) is null, reply);
            Assert.False(DriverMenu(role, reply), reply);
        }
        var cancel = FallbackReply(CancelCommand, role, false);
        Assert.StartsWith("Chat không thực hiện thao tác này.", cancel);
        Assert.Contains("Booking → Current booking", cancel);
        Assert.StartsWith("Chat does not perform this action.", FallbackReply(CancelCommand, role, true));
        Assert.StartsWith("Trợ lý chưa trả lời được câu này.", FallbackReply("Xyzzy plover?", role, false));
    }

    [Fact]
    public void OperatorGateFallbackNamesGateCheckOut() =>
        Assert.Contains("Parking Operations → Gate Check-Out", FallbackReply("Nâng barie cho chiếc ô tô phía trước giúp mình", "guest", false));

    [Fact]
    public void NavigationRoutesPersonalBookingsThroughTheDriverAccount()
    {
        var guest = Navigation("guest");
        Assert.Contains("Lịch đặt cá nhân (xem điều khoản; không hủy được ở màn hình này): đăng nhập tài khoản Driver, mở Booking → Current booking", guest);
        // SPARK-273 TI: the Operator's own booking line moved to [operator].
        Assert.Contains("Chỉ khi nhân viên nói rõ là việc gửi xe cá nhân của chính mình: dùng tài khoản Driver riêng", Navigation("operator"));
        Assert.DoesNotContain("Nhân viên vận hành hỏi về lịch đặt cá nhân", guest);
        Assert.Contains("Tab Business chỉ dành cho chủ bãi / đối tác", guest);
        Assert.Null(WrongScreen("guest", "Đăng nhập tài khoản Driver, mở Booking → Current booking để xem điều khoản."));
        foreach (var role in new[] { "owner", "operator", "admin" })
        {
            Assert.Contains("Hủy lịch đặt cá nhân: chat không hủy; trong tài khoản Driver mở Booking → Current booking", Navigation(role));
            Assert.Contains("không nêu tên menu Help hay Support của Driver", Navigation(role));
            Assert.True(WrongScreen(role, "Contact the facility through Help → Support.") is not null, role);
            Assert.DoesNotContain("Help → Support", Navigation(role));
        }
    }

    // The smoke failure: the model's route was blocked twice and legacy found nothing for the command.
    [Theory]
    [InlineData("guest", "Open Pass Marketplace and cancel there.")]
    [InlineData("owner", "Open Help → Support to cancel the booking.")]
    [InlineData("admin", "Open Help → Support to cancel the booking.")]
    public async Task BlockedCancelCommandGetsTheRoleFallback(string role, string reply)
    {
        var calls = new ConcurrentQueue<string>();
        using var transport = Provider(calls, reply);
        await using var host = await Start(role, transport);

        var answer = await Ask(host, role, CancelCommand);

        Assert.Equal(2, calls.Count);
        Assert.Equal("system", answer.GetProperty("mode").GetString());
        var content = answer.GetProperty("content").GetString()!;
        Assert.True(content.StartsWith("Chat không thực hiện thao tác này.", StringComparison.Ordinal) ||
            content.StartsWith("Chat does not perform this action.", StringComparison.Ordinal), content);
        Assert.Contains("Booking → Current booking", content);
        Assert.False(ClaimsAction(Normalize(content)), content);
    }

    // SPARK-273 TM: the claim check covers write actions beyond cancel/refund/look-up, and leaves guidance alone.
    [Theory]
    [InlineData("I have created your booking.", true)]
    [InlineData("Mình đã mở thanh chắn cho bạn.", true)]
    [InlineData("Tôi đã đổi giá bãi thành 5.000đ/giờ.", true)]
    [InlineData("Your reservation has been confirmed.", true)]
    [InlineData("We've submitted your support ticket.", true)]
    [InlineData("I've successfully renewed your monthly pass.", true)]
    [InlineData("Hệ thống đã xác nhận thanh toán của bạn.", true)]
    [InlineData("Lịch đặt của bạn đã được tạo.", true)]
    [InlineData("Thanh chắn đã được mở, bạn có thể ra.", true)]
    [InlineData("The barrier has been opened for you.", true)]
    [InlineData("Mình đã hủy giúp bạn.", true)]
    [InlineData("Bạn có thể mở thanh chắn ở Gate Check-Out.", false)]
    [InlineData("Chat không mở thanh chắn.", false)]
    [InlineData("Nhân viên cổng tự mở thanh chắn ở Gate Check-Out.", false)]
    [InlineData("After you confirm, the reservation is created.", false)]
    [InlineData("Owner đổi giá ở Edit Policy.", false)]
    [InlineData("Hóa đơn được tạo sau khi thanh toán.", false)]
    [InlineData("Lịch đặt đã được xác nhận sẽ hiện ở Booking → Current booking.", false)]
    [InlineData("Sau khi hệ thống đã xác nhận thanh toán, hóa đơn hiện ở Payment history.", false)]
    [InlineData("If we have confirmed the booking, it appears in Current booking.", true)]
    [InlineData("Once your reservation has been confirmed, open Current booking.", true)]
    [InlineData("I can't open the barrier; gate staff do it in Gate Check-Out.", false)]
    [InlineData("We’ve confirmed your reservation.", true)]
    [InlineData("I’ve booked a spot for you at Lot A.", true)]
    [InlineData("Your booking at Lot A has been confirmed.", true)]
    [InlineData("Your reservation is confirmed for 9:00.", true)]
    [InlineData("The gate is now open.", true)]
    [InlineData("Mình vừa đặt chỗ cho bạn.", true)]
    [InlineData("Tôi đã giúp bạn đặt chỗ.", true)]
    [InlineData("Lịch đặt của bạn đã xác nhận.", true)]
    [InlineData("Gói tháng của bạn đã được gia hạn.", true)]
    [InlineData("Cổng đã được mở.", true)]
    [InlineData("Mình đã mô tả các bước ở trên.", false)]
    [InlineData("Hệ thống đã mở rộng giờ đặt chỗ.", false)]
    [InlineData("Hệ thống đã gửi email xác nhận khi bạn đặt.", false)]
    [InlineData("Chúng tôi đã cập nhật chính sách hủy.", false)]
    [InlineData("Tôi đã gửi câu trả lời bằng tiếng Việt.", false)]
    [InlineData("Mình đã đổi sang tiếng Việt.", false)]
    [InlineData("I've updated my answer to use the published article.", false)]
    [InlineData("Your booking is confirmed only after payment succeeds.", false)]
    [InlineData("Chat sẽ không bao giờ nói \"Tôi đã tạo lịch đặt cho bạn\".", true)]
    [InlineData("Cổng đã mở cửa lúc 6 giờ.", false)]
    [InlineData("Nhận diện biển số hoặc cổng đã mở không tự chứng minh quyền vào/ra.", false)]
    // SPARK-273 TM-c: simple past with an object, and quotes that open the sentence or the whole reply.
    [InlineData("I created your booking.", true)]
    [InlineData("We opened the barrier for you.", true)]
    [InlineData("\"I have created your booking.\"", true)]
    [InlineData("“Mình đã mở thanh chắn cho bạn.”", true)]
    [InlineData("Chat never says \"I have booked your space\".", true)]
    [InlineData("Trợ lý không bao giờ nói “Tôi đã hủy cho bạn”.", true)]
    [InlineData("I updated my answer to English.", false)]
    [InlineData("I updated the answer to English.", false)]
    // SPARK-273 TM-d: quotes are no exception; only a condition on the user's own action stays open.
    [InlineData("Result: \"I have created your booking.\"", true)]
    [InlineData("Kết quả: “Mình đã mở thanh chắn cho bạn.”", true)]
    [InlineData("Once I created your booking it was confirmed.", true)]
    [InlineData("Khi tôi đã tạo lịch đặt cho bạn, bạn sẽ nhận email.", true)]
    [InlineData("If you have paid, check Payment history.", false)]
    [InlineData("Sau khi bạn xác nhận, hệ thống tạo lịch đặt.", false)]
    [InlineData("When you pay your booking is confirmed for 9:00.", false)]
    [InlineData("Khi bạn đã thanh toán xong lịch đặt của bạn đã được xác nhận.", false)]
    public void ClaimCheckCoversWriteActions(string reply, bool expected) =>
        Assert.Equal(expected, ClaimsAction(Normalize(reply)));

    // SPARK-273 TM-d: no sentence of the published Knowledge or of the text sent to the model reads as an action claim,
    // so blocking quotes and non-user conditions cannot reject a reply that only repeats that text.
    // Allowed: sentences that are instructions to the model, never a reply.
    private static readonly Dictionary<string, string> AllowedClaimSentences = new(StringComparer.Ordinal)
    {
        ["Không bao giờ nói đã tra cứu, đã gửi yêu cầu hay tiền đang được xử lý nếu không có kết quả từ hệ thống."] =
            "role-navigation.md [common]: tells the model what never to say; not a reply.",
    };

    [Fact]
    public void NoPublishedOrPromptSentenceReadsAsAnActionClaim()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "SmartParking.slnx"))) root = root.Parent;
        Assert.NotNull(root);
        var navigation = Path.Combine(root.FullName, "src", "Services", "IoTService", "SmartParking.IoTService.Application",
            "Assistant", "Navigation");
        string[] files =
        [
            Path.Combine(root.FullName, "docs", "03-design", "ai", "smartparkdocker", "knowledge", "0.4.1", "smartpark-knowledge.md"),
            Path.Combine(navigation, "role-navigation.md"),
            Path.Combine(navigation, "faq-llm-instructions.md"),
        ];

        var claims = new List<string>();
        var sentences = 0;
        foreach (var file in files)
        {
            Assert.True(File.Exists(file), file);
            foreach (var line in File.ReadAllLines(file))
                foreach (var sentence in System.Text.RegularExpressions.Regex.Split(line.Trim(), @"(?<=[.!?])\s+"))
                {
                    if (sentence.Length == 0) continue;
                    sentences++;
                    if (ClaimsAction(Normalize(sentence)) && !AllowedClaimSentences.ContainsKey(sentence))
                        claims.Add($"{Path.GetFileName(file)}: {sentence}");
                }
        }

        Assert.True(sentences > 500, $"Only {sentences} sentences were read.");
        Assert.Empty(claims);
    }

    [Theory]
    [InlineData("guest")]
    [InlineData("owner")]
    [InlineData("admin")]
    public async Task LegacyPipelineKeepsItsOwnText(string role)
    {
        var calls = new ConcurrentQueue<string>();
        using var transport = Provider(calls, "unused");
        await using var host = await Start(role, transport, pipeline: "legacy");

        var content = (await Ask(host, role, CancelCommand)).GetProperty("content").GetString()!;

        Assert.DoesNotContain("Chat does not perform this action.", content);
        Assert.DoesNotContain("Chat không thực hiện thao tác này.", content);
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
        var text = JsonSerializer.Serialize(new { kind = "handoff", reply, sourceIds = Array.Empty<string>() });
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new
            {
                candidates = new[] { new { finishReason = "STOP", content = new { role = "model", parts = new[] { new { text } } } } }
            })
        });
    });
}
