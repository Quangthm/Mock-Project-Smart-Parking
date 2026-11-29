using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using static SmartParking.IoTService.Tests.KnowledgeChatPipelineHost;

namespace SmartParking.IoTService.Tests;

// SPARK-273 TI: a signed-in Operator asks the public FAQ endpoint with its bearer and gets Operator navigation.
// Any other request, including an invalid token, stays an anonymous Guest request and is never rejected.
public sealed class GuestOperatorRoleTests
{
    private const string TraceCategory = "SmartParking.IoTService.Application.Assistant.Knowledge.FaqRequestTrace";
    private const string Question = "Where can staff check a parking fee that was collected at the gate?";
    private const string Reply = "Check the session in Parking Operations → Gate Check-Out.";

    [Fact]
    public async Task AnAnonymousGuestKeepsGuestNavigation()
    {
        var bodies = new ConcurrentQueue<string>();
        var logs = new CapturedLogs();
        await using var host = await Start("guest", Provider(bodies), logs: logs);

        var answer = await Data(await host.PostGuestWith(Question, null));

        Assert.Equal("guest", Role(Assert.Single(bodies)));
        Assert.Contains("## [guest]", Navigation(bodies.Single()));
        Assert.DoesNotContain("## [operator]", Navigation(bodies.Single()));
        Assert.Contains("Role: guest", Assert.Single(logs.Lines(TraceCategory)));
        Assert.Equal("ai", answer.GetProperty("mode").GetString());
    }

    [Fact]
    public async Task AVerifiedOperatorTokenGetsOperatorNavigationWithoutHistory()
    {
        var bodies = new ConcurrentQueue<string>();
        var logs = new CapturedLogs();
        await using var host = await Start("operator", Provider(bodies), logs: logs);

        var answer = await Data(await host.PostGuest(Question));
        await Data(await host.PostGuest("And where are the reconciliation reports?"));

        var sent = bodies.ToArray();
        Assert.Equal(2, sent.Length);
        foreach (var body in sent)
        {
            Assert.Equal("operator", Role(body));
            Assert.Contains("## [operator]", Navigation(body));
            Assert.DoesNotContain("## [guest]", Navigation(body));
            // Stateless like Guest: the client transcript and the earlier question are never sent.
            Assert.Equal(0, Input(body).GetProperty("history").GetArrayLength());
            Assert.DoesNotContain("guest-client-history-marker", body);
        }
        Assert.DoesNotContain(Question, sent[1]);
        Assert.All(logs.Lines(TraceCategory), line => Assert.Contains("Role: operator", line));
        Assert.Equal("ai", answer.GetProperty("mode").GetString());
        // The reply of a signed-in Operator never asks it to sign in.
        Assert.Equal(0, answer.GetProperty("actions").GetArrayLength());
        // The conversation endpoint still refuses Operator.
        using var conversation = await host.PostConversation();
        Assert.Equal(HttpStatusCode.Forbidden, conversation.StatusCode);
    }

    [Theory]
    [InlineData("expired")]
    [InlineData("foreign-key")]
    [InlineData("driver")]
    [InlineData("owner")]
    [InlineData("malformed")]
    [InlineData("issuer")]
    [InlineData("audience")]
    [InlineData("Operator")]
    [InlineData("basic")]
    public async Task AnyOtherTokenStaysAnonymousGuestWithoutRejection(string variant)
    {
        var bodies = new ConcurrentQueue<string>();
        var logs = new CapturedLogs();
        await using var host = await Start("guest", Provider(bodies), logs: logs);
        using var foreign = RSA.Create(2048);
        var token = variant switch
        {
            "expired" => host.Token("operator", host.Now.AddSeconds(-5)),
            "foreign-key" => host.Token("operator", host.Now.AddMinutes(15), foreign),
            "malformed" => "not-a-jwt",
            "issuer" => host.Token("operator", host.Now.AddMinutes(15), issuer: "another-issuer"),
            "audience" => host.Token("operator", host.Now.AddMinutes(15), audience: "another-audience"),
            "basic" => host.Token("operator", host.Now.AddMinutes(15)),
            _ => host.Token(variant, host.Now.AddMinutes(15))
        };

        using var response = variant == "basic"
            ? await host.Send(new HttpRequestMessage(HttpMethod.Post, "/api/assistant/guest/messages")
            {
                Content = JsonContent.Create(new { requestId = Guid.NewGuid(), message = Question, locale = "auto" }),
                Headers = { Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Basic", token) }
            })
            : await host.PostGuestWith(Question, token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("guest", Role(Assert.Single(bodies)));
        Assert.Contains("Role: guest", Assert.Single(logs.Lines(TraceCategory)));
    }

    [Fact]
    public async Task TheBodyCannotClaimTheOperatorRole()
    {
        var bodies = new ConcurrentQueue<string>();
        await using var host = await Start("guest", Provider(bodies));

        using var response = await host.PostGuestWith(Question, null, new { role = "operator", Role = "operator" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("guest", Role(Assert.Single(bodies)));
    }

    // A verified Operator has its own window per account; anonymous callers keep the per-address window.
    [Fact]
    public async Task AVerifiedOperatorHasItsOwnRateWindow()
    {
        var bodies = new ConcurrentQueue<string>();
        await using var host = await Start("guest", Provider(bodies));
        for (var i = 0; i < 10; i++)
            await Data(await host.PostGuestWith(Question, null));

        using (var limited = await host.PostGuestWith(Question, null))
            Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        using (var forged = await host.PostGuestWith(Question, host.Token("operator", host.Now.AddSeconds(-5))))
            Assert.Equal(HttpStatusCode.TooManyRequests, forged.StatusCode);
        var operatorAnswer = await Data(await host.PostGuestWith(Question, host.Token("operator", host.Now.AddMinutes(15))));

        Assert.Equal("ai", operatorAnswer.GetProperty("mode").GetString());
        Assert.Equal("operator", Role(bodies.Last()));
    }

    // Review M2 M1 (smoke R2-OPR06): an operational question routed to a Driver booking screen is rewritten once.
    private const string FeeQuestion = "Tiền thu ở cổng vừa mất kết nối, không rõ đã nhận chưa, nhân viên kiểm ở đâu?";
    private const string DriverRoute = "Chat không xác nhận giao dịch. Bạn cần đăng nhập tài khoản Driver, mở Booking → Payment history để kiểm tra.";
    private const string WorkspaceRoute = "Chat không xác nhận giao dịch. Tìm lại phiên ở Parking Operations → Gate Check-Out hoặc Parking History.";

    [Fact]
    public async Task AnOperatorSentToADriverScreenForOperationalWorkIsRewritten()
    {
        var bodies = new ConcurrentQueue<string>();
        var logs = new CapturedLogs();
        await using var host = await Start("operator", Provider(bodies, DriverRoute, WorkspaceRoute), logs: logs);

        var answer = await Data(await host.PostGuest(FeeQuestion));

        Assert.Equal(2, bodies.Count);
        Assert.Equal(WorkspaceRoute, answer.GetProperty("content").GetString());
        Assert.Contains("Driver account screen (Payment history)", bodies.Last());
        var line = Assert.Single(logs.Lines(TraceCategory));
        Assert.Contains("RepairTrigger: driver_route", line);
        Assert.Contains("Repair: accepted", line);
    }

    [Fact]
    public async Task AnOperatorStillSentToADriverScreenFallsBack()
    {
        var bodies = new ConcurrentQueue<string>();
        var logs = new CapturedLogs();
        await using var host = await Start("operator", Provider(bodies, DriverRoute, DriverRoute), logs: logs);

        var answer = await Data(await host.PostGuest(FeeQuestion));

        Assert.NotEqual("ai", answer.GetProperty("mode").GetString());
        Assert.DoesNotContain("Payment history", answer.GetProperty("content").GetString());
        Assert.Contains("FallbackReason: driver_route", Assert.Single(logs.Lines(TraceCategory)));
    }

    [Theory]
    [InlineData("Hóa đơn gửi xe cá nhân của tôi xem ở đâu?", "Dùng tài khoản Driver riêng, mở Booking → Payment history.")]
    [InlineData("Hủy lịch giúp tôi, tôi đồng ý", "Chat không hủy. Dùng tài khoản Driver riêng, mở Booking → Current booking để xem điều khoản.")]
    [InlineData("Tài xế tạo tài khoản ở đâu?", "Tài xế tạo tài khoản ở Sign Up → tab Driver, màn hình Create Account.")]
    public async Task OwnParkingAndDriverGuidanceKeepTheirScreensForAnOperator(string question, string reply)
    {
        var bodies = new ConcurrentQueue<string>();
        await using var host = await Start("operator", Provider(bodies, reply));

        var answer = await Data(await host.PostGuest(question));

        Assert.Single(bodies);
        Assert.Equal(reply, answer.GetProperty("content").GetString());
    }

    // The browser preflight of the Operator widget: Authorization is an allowed request header.
    [Fact]
    public async Task ThePreflightAllowsTheAuthorizationHeader()
    {
        var bodies = new ConcurrentQueue<string>();
        await using var host = await Start("guest", Provider(bodies),
            configuration: new Dictionary<string, string?> { ["Assistant:Guest:AllowedOrigins:0"] = "http://localhost:5173" });
        using var preflight = new HttpRequestMessage(HttpMethod.Options, "/api/assistant/guest/messages");
        preflight.Headers.Add("Origin", "http://localhost:5173");
        preflight.Headers.Add("Access-Control-Request-Method", "POST");
        preflight.Headers.Add("Access-Control-Request-Headers", "authorization,content-type");

        using var response = await host.Send(preflight);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Contains("authorization", string.Join(",", response.Headers.GetValues("Access-Control-Allow-Headers")),
            StringComparison.OrdinalIgnoreCase);
        Assert.Empty(bodies);
    }

    private static JsonElement Input(string body)
    {
        using var wire = JsonDocument.Parse(body);
        var text = wire.RootElement.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString()!;
        using var input = JsonDocument.Parse(text);
        return input.RootElement.Clone();
    }

    private static string Role(string body) => Input(body).GetProperty("role").GetString()!;

    private static string Navigation(string body) => Input(body).GetProperty("navigation").GetString()!;

    // Each call returns the next scripted reply; the last one repeats.
    private static KnowledgeChatProviderTransport Provider(ConcurrentQueue<string> bodies, params string[] replies) => new(async (request, ct) =>
    {
        bodies.Enqueue(await request.Content!.ReadAsStringAsync(ct));
        var reply = replies.Length == 0 ? Reply : replies[Math.Min(bodies.Count, replies.Length) - 1];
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
